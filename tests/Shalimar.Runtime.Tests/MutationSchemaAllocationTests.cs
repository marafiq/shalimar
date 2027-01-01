using System.Text.Json;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class MutationSchemaAllocationTests
{
    private static MutationSchemaNode Text() => new(MutationSchemaKind.String);
    private static MutationInputSchema Schema(MutationSchemaNode root) => new(root, new Dictionary<string, MutationSchemaNode>());
    private static IReadOnlyList<MutationValidationError> Validate(MutationInputSchema schema, string json)
    {
        using var document = JsonDocument.Parse(json); // Deliberately permissive: public Validate must detect duplicates.
        return schema.Validate(document.RootElement);
    }

    [Theory]
    [InlineData(63)] [InlineData(64)] [InlineData(65)]
    public void PropertyMaskBoundariesPreserveDuplicatesRequirednessAndDeclarationOrder(int count)
    {
        var properties = Enumerable.Range(0, count).Select(i => new MutationSchemaProperty("p" + (count - i), Text())).ToArray();
        var schema = Schema(new(MutationSchemaKind.Object, properties: properties));
        var values = properties.ToDictionary(p => p.Name, _ => "value");
        Assert.Empty(Validate(schema, JsonSerializer.Serialize(values)));
        var last = properties[^1].Name;
        var json = JsonSerializer.Serialize(values);
        var duplicate = Validate(schema, json[..^1] + ",\"" + last + "\":\"again\"}");
        Assert.Equal("duplicate", Assert.Single(duplicate).Code);
        Assert.Equal("/" + last, duplicate[0].Path);
        values.Remove(last);
        var missing = Assert.Single(Validate(schema, JsonSerializer.Serialize(values)));
        Assert.Equal("required", missing.Code);
        Assert.Equal("/" + last, missing.Path);
        Assert.Equal(properties.Take(64).Select(p => "/" + p.Name), Validate(schema, "{}").Select(error => error.Path));
    }

    [Fact]
    public void DuplicateMapsAnyAndUnknownPropertiesRemainRejected()
    {
        var map = Schema(new(MutationSchemaKind.Map, children: [Text()], properties: [new("known", Text(), true)]));
        Assert.Equal("duplicate", Assert.Single(Validate(map, "{\"x\":\"a\",\"x\":\"b\"}")).Code);
        Assert.Equal("duplicate", Assert.Single(Validate(map, "{\"known\":\"a\",\"known\":\"b\"}")).Code);
        var any = Schema(new(MutationSchemaKind.Any));
        var duplicate = Assert.Single(Validate(any, "[{\"a/b~\":{\"x\":1,\"x\":2}}]"));
        Assert.Equal("/0/a~1b~0/x", duplicate.Path);
        Assert.Equal("duplicate", duplicate.Code);
        var unknown = Validate(Schema(new(MutationSchemaKind.Object)), "{\"x\":1,\"x\":2}");
        Assert.Equal(new[] { "unknown", "duplicate" }, unknown.Select(error => error.Code));
    }

    [Fact]
    public void NestedArrayMapPathsAreEscapedOnlyInReportedErrors()
    {
        var schema = Schema(new(MutationSchemaKind.Object, properties:
            [new("a/~", new(MutationSchemaKind.Array, children: [new(MutationSchemaKind.Map, children: [Text()])]))]));
        var error = Assert.Single(Validate(schema, "{\"a/~\":[{\"good\":\"yes\"},{\"/~\":null}]}"));
        Assert.Equal("/a~1~0/1/~1~0", error.Path);
        Assert.Equal("type", error.Code);
    }

    [Fact]
    public void NullableAndOverlappingUnionsPreserveAlternativeSelectionAndPathStack()
    {
        var literal = new MutationSchemaNode(MutationSchemaKind.Union, children:
            [new(MutationSchemaKind.StringLiteral, "first"), new(MutationSchemaKind.StringLiteral, "second")]);
        var nullable = new MutationSchemaNode(MutationSchemaKind.Union, children: [literal, new(MutationSchemaKind.Null)]);
        var schema = Schema(new(MutationSchemaKind.Array, children: [nullable]));
        Assert.Empty(Validate(schema, "[null,\"second\",\"first\"]"));
        Assert.Equal(new[] { "/1", "/3" }, Validate(schema, "[null,\"bad\",\"second\",\"wrong\"]").Select(error => error.Path));
        var objects = Schema(new(MutationSchemaKind.Union, children:
            [new(MutationSchemaKind.Object, properties: [new("a", Text())]), new(MutationSchemaKind.Object, properties: [new("b", Text())])]));
        Assert.Empty(Validate(objects, "{\"b\":\"second\"}"));
    }

    [Fact]
    public void OptionalPropertiesErrorCapAndCancellationRemainExact()
    {
        var schema = Schema(new(MutationSchemaKind.Object, properties: [new("optional", Text(), true)]));
        Assert.Empty(Validate(schema, "{}"));
        Assert.Equal(64, Validate(schema, JsonSerializer.Serialize(Enumerable.Range(0, 100).ToDictionary(i => "x" + i, _ => true))).Count);
        var array = Schema(new(MutationSchemaKind.Array, children: [Text()]));
        Assert.Equal(64, Validate(array, "[" + string.Join(',', Enumerable.Repeat("null", 100)) + "]").Count);
        using var document = JsonDocument.Parse("{}");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => schema.Validate(document.RootElement, cancellation.Token));
        Assert.Empty(schema.Validate(document.RootElement));
    }
}
