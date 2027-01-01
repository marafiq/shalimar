using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Shalimar.FluentValidation.Tests;

public sealed class TraversalTests
{
    [Fact]
    public async Task MultipleFailuresReadEachMemberAndEnumerateEachSequenceOnce()
    {
        var request = new CountingRequest();
        var errors = await new CountingValidator().ValidateAsync(request, new DefaultHttpContext(), default);
        Assert.Equal(new[] { "/names/1", "/names/0", "/names/1" }, errors.Select(error => error.Path));
        Assert.Equal(1, request.Reads);
        Assert.Equal(1, request.Sequence.Enumerations);
        Assert.Equal(2, request.Sequence.Advances);
        Assert.Equal(1, request.Sequence.Disposals);
    }

    [Fact]
    public async Task CancellationDuringMappingDisposesTheEnumerator()
    {
        using var cancellation = new CancellationTokenSource();
        var request = new CountingRequest();
        request.Sequence.OnMove = () => cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new CountingValidator().ValidateAsync(request, new DefaultHttpContext(), cancellation.Token));
        Assert.Equal(1, request.Sequence.Advances);
        Assert.Equal(1, request.Sequence.Disposals);
    }

    [Fact]
    public async Task NullCollectionFailureDoesNotAttemptToTraverseItsValue()
    {
        var request = new NullableRequest(null);
        var error = Assert.Single(await new NullableValidator().ValidateAsync(request, new DefaultHttpContext(), default));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(request, ShalimarMutationProtocol.InputJsonOptions));
        Assert.Equal("/items", error.Path);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("items").ValueKind);
    }

    [Fact]
    public async Task TaggedDictionaryPropertyIsNotGivenAnArrayValuesEnvelope()
    {
        var request = new DictionaryRequest(new SpecialMap());
        var error = Assert.Single(await new MapValidator().ValidateAsync(request, new DefaultHttpContext(), default));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(request, ShalimarMutationProtocol.InputJsonOptions));
        Assert.Equal("/map", error.Path);
        Assert.Equal("map", json.RootElement.GetProperty("map").GetProperty("kind").GetString());
        Assert.False(json.RootElement.GetProperty("map").TryGetProperty("$values", out _));
    }

    [Fact]
    public async Task TaggedDictionaryIndexesStillFailRatherThanInventingKeys()
    {
        Map request = new SpecialMap { ["actual/key"] = "" };
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new MapIndexedValidator().ValidateAsync(request, new DefaultHttpContext(), default));
    }

    public sealed class CountingRequest
    {
        [JsonIgnore] public int Reads { get; private set; }
        [JsonIgnore] public CountingSequence Sequence { get; } = new();
        public CountingSequence Names { get { Reads++; return Sequence; } }
    }
    public sealed class CountingSequence : IEnumerable<string>
    {
        public int Enumerations { get; private set; }
        public int Advances { get; private set; }
        public int Disposals { get; private set; }
        public Action? OnMove { get; set; }
        public IEnumerator<string> GetEnumerator()
        {
            Enumerations++;
            try
            {
                for (var index = 0; index < 2; index++) { Advances++; OnMove?.Invoke(); yield return ""; }
            }
            finally { Disposals++; }
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
    private sealed class CountingValidator : ShalimarValidator<CountingRequest>
    {
        public CountingValidator() => RuleFor(value => value).Custom((_, context) =>
        {
            context.AddFailure("Names[1]", "First error.");
            context.AddFailure("Names[0]", "Second error.");
            context.AddFailure("Names[1]", "Third error.");
        });
    }
    public sealed record NullableRequest(List<string>? Items);
    private sealed class NullableValidator : ShalimarValidator<NullableRequest> { public NullableValidator() => RuleFor(value => value.Items).NotNull(); }
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(SpecialMap), "map")]
    public abstract class Map : Dictionary<string, string> { }
    public sealed class SpecialMap : Map { }
    public sealed record DictionaryRequest(Map Map);
    private sealed class MapIndexedValidator : ShalimarValidator<Map> { public MapIndexedValidator() => RuleForEach(value => value).Must(pair => pair.Value.Length > 0); }
    private sealed class MapValidator : ShalimarValidator<DictionaryRequest> { public MapValidator() => RuleFor(value => value.Map).NotEmpty(); }
}
