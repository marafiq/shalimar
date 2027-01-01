using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;
namespace Shalimar.Runtime.Tests;
public class StrictEnumTests
{
    [JsonConverter(typeof(ShalimarEnumConverter<Stage>))]
    public enum Stage { Lead, InProgress, Won }
    public record Envelope(Stage Stage, Stage? Optional, Stage[] Values, Dictionary<Stage, string> Map);
    [Flags] public enum Flags { None = 0, One = 1 }
    public enum Alias { First = 1, Second = 1 }
    public enum Empty { }
    public enum CustomName { [JsonStringEnumMemberName("custom")] First }

    [Fact]
    public void ExactNamesRoundTripThroughNestedNullableArrayAndMap()
    {
        var value = new Envelope(Stage.InProgress, null, [Stage.Won], new() { [Stage.Lead] = "new" });
        var json = JsonSerializer.Serialize(value);
        Assert.Contains("\"InProgress\"", json);
        var result = JsonSerializer.Deserialize<Envelope>(json)!;
        Assert.Equal(value.Stage, result.Stage);
        Assert.Null(result.Optional);
        Assert.Equal(value.Values, result.Values);
        Assert.Equal("new", result.Map[Stage.Lead]);
        Assert.Equal(Stage.Won, JsonSerializer.Deserialize<Stage?>("\"Won\""));
        Assert.Null(JsonSerializer.Deserialize<Stage?>("null"));
    }
    [Theory]
    [InlineData("0")]
    [InlineData("99")]
    [InlineData("\"0\"")]
    [InlineData("\"lead\"")]
    [InlineData("\" Lead\"")]
    [InlineData("\"Lead, Won\"")]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("{}")]
    public void RejectsAnythingOutsideDeclaredNames(string json) => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Stage>(json));
    [Fact]
    public void UndefinedValuesCannotBeSerialized() => Assert.Throws<JsonException>(() => JsonSerializer.Serialize((Stage)99));
    [Fact]
    public void MapKeysFollowTheSameFiniteContract()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Dictionary<Stage, string>>("{\"lead\":\"x\"}"));
        Assert.Throws<JsonException>(() => JsonSerializer.Serialize(new Dictionary<Stage, string> { [(Stage)99] = "x" }));
    }
    [Fact]
    public void AmbiguousOrOpenDefinitionsAreRejected()
    {
        Assert.Throws<InvalidOperationException>(() => new ShalimarEnumConverter<Flags>());
        Assert.Throws<InvalidOperationException>(() => new ShalimarEnumConverter<Alias>());
        Assert.Throws<InvalidOperationException>(() => new ShalimarEnumConverter<Empty>());
        Assert.Throws<InvalidOperationException>(() => new ShalimarEnumConverter<CustomName>());
    }
}
