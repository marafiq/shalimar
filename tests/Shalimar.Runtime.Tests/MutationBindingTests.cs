using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Xunit;

namespace Shalimar.Runtime.Tests;

public sealed record BindingChild(DateOnly Date);
[JsonConverter(typeof(ShalimarEnumConverter<BindingStatus>))]
public enum BindingStatus { Open, Closed }
public sealed record BindingInput(DateOnly Date, Guid Id, int Count, BindingChild[] Items, Dictionary<string, DateOnly> Dates,
    [property: JsonPropertyName("release.date/~'\"")] DateOnly Renamed, BindingStatus Status);

public class MutationBindingTests
{
    public static MutationContract Contract { get; } = new("binding", "/binding", typeof(BindingInput), typeof(WriteSuccess), typeof(WriteError),
        new(new(MutationSchemaKind.Object, properties:
        [
            new("date", new(MutationSchemaKind.String)), new("id", new(MutationSchemaKind.String)), new("count", new(MutationSchemaKind.Number)),
            new("items", new(MutationSchemaKind.Array, children: [new(MutationSchemaKind.Object, properties: [new("date", new(MutationSchemaKind.String))])])),
            new("dates", new(MutationSchemaKind.Map, children: [new(MutationSchemaKind.String)])),
            new("release.date/~'\"", new(MutationSchemaKind.String)),
            new("status", new(MutationSchemaKind.Union, children: [new(MutationSchemaKind.StringLiteral, "Open"), new(MutationSchemaKind.StringLiteral, "Closed")]))
        ]), new Dictionary<string, MutationSchemaNode>()));

    public static MutationContract RootContract { get; } = new("binding-root", "/binding-root", typeof(int), typeof(WriteSuccess), typeof(WriteError),
        new(new(MutationSchemaKind.Number), new Dictionary<string, MutationSchemaNode>()));

    [Fact]
    public async Task RootScalarBindingFailureIsASanitizedRootValidationError()
    {
        var calls = 0;
        await using var server = await MutationProtocolTests.Start(app => app.MapMutation<int, WriteSuccess, WriteError>("binding-root", "/binding-root", (input, _, token) =>
        {
            Interlocked.Increment(ref calls);
            return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new("unexpected")));
        }));
        using var request = MutationProtocolTests.Request(await MutationProtocolTests.Token(server.Client), "2147483648", "/binding-root");
        using var response = await server.Client.SendAsync(request);
        Assert.Equal(422, (int)response.StatusCode);
        using var envelope = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = Assert.Single(envelope.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal("", error.GetProperty("path").GetString());
        Assert.Equal("conversion", error.GetProperty("code").GetString());
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("date", "/date")]
    [InlineData("id", "/id")]
    [InlineData("fraction", "/count")]
    [InlineData("overflow", "/count")]
    [InlineData("array", "/items/0/date")]
    [InlineData("dictionary", "/dates/region.key~1~0'\"")]
    [InlineData("renamed", "/release.date~1~0'\"")]
    [InlineData("enum", "/status")]
    public async Task HttpBindingFailuresHaveSafeFieldErrorsBeforeHandler(string scenario, string expectedPath)
    {
        var calls = 0;
        await using var server = await MutationProtocolTests.Start(app => app.MapMutation<BindingInput, WriteSuccess, WriteError>("binding", "/binding", (input, _, token) =>
        {
            Interlocked.Increment(ref calls);
            return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new("unexpected")));
        }));
        var input = new BindingInput(new(2026, 6, 18), Guid.NewGuid(), 1, [new(new(2026, 6, 18))], new() { ["region.key/~'\""] = new(2026, 6, 18) }, new(2026, 6, 18), BindingStatus.Open);
        var json = JsonNode.Parse(JsonSerializer.Serialize(input, ShalimarMutationProtocol.InputJsonOptions))!;
        switch (scenario)
        {
            case "date": json["date"] = ""; break;
            case "id": json["id"] = "sensitive-invalid-id"; break;
            case "fraction": json["count"] = 1.5; break;
            case "overflow": json["count"] = 2147483648L; break;
            case "array": json["items"]![0]!["date"] = "sensitive-invalid-date"; break;
            case "dictionary": json["dates"]!["region.key/~'\""] = "sensitive-invalid-date"; break;
            case "renamed": json["release.date/~'\""] = "sensitive-invalid-date"; break;
            case "enum": json["status"] = "sensitive-invalid-enum"; break;
        }
        using var request = MutationProtocolTests.Request(await MutationProtocolTests.Token(server.Client), json.ToJsonString(), "/binding");
        using var response = await server.Client.SendAsync(request);
        Assert.Equal(422, (int)response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        using var envelope = JsonDocument.Parse(text);
        Assert.Equal("validation", envelope.RootElement.GetProperty("kind").GetString());
        var error = Assert.Single(envelope.RootElement.GetProperty("errors").EnumerateArray());
        Assert.Equal(expectedPath, error.GetProperty("path").GetString());
        if (scenario != "enum") Assert.Equal("conversion", error.GetProperty("code").GetString());
        Assert.DoesNotContain("sensitive-invalid", text);
        Assert.DoesNotContain("System.", text);
        Assert.DoesNotContain("BytePositionInLine", text);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("{\"a.b\":1,\"a\":{\"b\":2}}", "$.a.b", "")]
    [InlineData("{\"a.b\":1,\"a\":{\"b\":2}}", "$['a.b']", "/a.b")]
    [InlineData("{\"a\":1}", "$.missing", "")]
    [InlineData("{\"a\":1}", "not-a-path", "")]
    [InlineData("{\"a\":1}", "$", "")]
    [InlineData("{\"a\":1}", null, "")]
    public void UnmappableAndAmbiguousPathsFallBackToRoot(string json, string? path, string expected)
    {
        using var document = JsonDocument.Parse(json);
        Assert.Equal(expected, Resolve(document.RootElement, path));
    }

    [Fact]
    public void PathResolutionHasABoundedSearchBudget()
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(Enumerable.Range(0, 5000).ToDictionary(index => "p" + index, _ => 0)));
        Assert.Equal("", Resolve(document.RootElement, "$.p4999"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = Assert.Throws<TargetInvocationException>(() => Resolve(document.RootElement, "$.p1", cancellation.Token));
        Assert.IsType<OperationCanceledException>(failure.InnerException);
    }

    private static string Resolve(JsonElement document, string? path, CancellationToken token = default) =>
        (string)typeof(ShalimarProtocol).Assembly.GetType("Shalimar.MutationBindingPath")!
            .GetMethod("Resolve", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [document, path, token])!;
}
