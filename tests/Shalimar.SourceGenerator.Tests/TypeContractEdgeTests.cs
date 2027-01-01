using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class TypeContractEdgeTests
{
    [Fact]
    public async Task NullableGenericArgumentsProduceDistinctContracts()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record Box<T>(T Value);
            public record RootProps(Box<string> Required, Box<string?> Nullable);
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("\"value\": string;", ts);
        Assert.Contains("\"value\": string | null;", ts);
        await GeneratorTestHarness.CheckTypeScript(ts);
    }

    [Fact]
    public async Task ConditionalIgnorePreservesNullableCollectionElements()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record RootProps(
                [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<string?>? Values,
                [property: JsonIgnore(Condition = JsonIgnoreCondition.Always)] Action Hidden);
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("\"values\"?: Array<string | null>;", ts);
        Assert.DoesNotContain("hidden", ts);
        await GeneratorTestHarness.CheckTypeScript(ts);
    }

    [Fact]
    public async Task ExplicitStringEnumUsesMemberNamesAndNumericFallback()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            [JsonConverter(typeof(JsonStringEnumConverter<State>))]
            public enum State { [JsonStringEnumMemberName("ready-now")] Ready, Done }
            public record RootProps(State State);
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("\"Done\" | \"ready-now\" | number", ts);
        await GeneratorTestHarness.CheckTypeScript(ts);
    }

    [Theory]
    [InlineData("public record RootProps(object Value);")]
    [InlineData("public record RootProps(int[,] Value);")]
    [InlineData("public record RootProps((int X, int Y) Value);")]
    [InlineData("public record RootProps(Action Value);")]
    [InlineData("public record RootProps([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int Value);")]
    [InlineData("public record RootProps([property: JsonPropertyName(null)] string Value);")]
    [InlineData("public record RootProps([property: JsonNumberHandling((JsonNumberHandling)8)] int Value);")]
    [InlineData("public record RootProps([property: JsonExtensionData] Dictionary<string, JsonElement> Value);")]
    public void UnsupportedWireShapesNeverProduceArtifacts(string declaration)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(declaration));
        result.AssertRejected();
    }

    [Fact]
    public async Task NumberHandlingAgreesWithSerializedValues()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record RootProps(
                [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal Amount,
                [property: JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] double Value);
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(
                    new RootProps(12345678901234567890.123456789m, double.NaN),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        var json = GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize");
        Assert.Contains("\"amount\": string;", ts);
        Assert.Contains("\"NaN\"", ts);
        await GeneratorTestHarness.CheckTypeScript(ts + "\nconst sample: T_RootProps = " + json + ";");
    }

    [Fact]
    public async Task RenamedHiddenPropertiesMatchActualSerialization()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public class Parent {
                [JsonPropertyName("originalValue")]
                public string Value { get; set; } = "parent";
            }
            public class RootProps : Parent {
                [JsonPropertyName("newValue")]
                public new int Value { get; set; } = 42;
            }
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(new RootProps(),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        var json = GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize");
        Assert.Contains("\"originalValue\": string;", ts);
        Assert.Contains("\"newValue\": number;", ts);
        Assert.Contains("originalValue", json);
        Assert.Contains("newValue", json);
        await GeneratorTestHarness.CheckTypeScript(ts + "\nconst sample: T_RootProps = " + json + ";");
    }

    [Theory]
    [InlineData("[JsonConverter(typeof(JsonStringEnumConverter<Other>))] public enum State { Ready } public enum Other { Done } public record RootProps(State Value);")]
    [InlineData("public enum State { Ready } public enum Other { Done } public record RootProps([property: JsonConverter(typeof(JsonStringEnumConverter<Other>))] State Value);")]
    [InlineData("public enum State { Ready } public record RootProps([property: JsonConverter(typeof(JsonStringEnumConverter<>))] State Value);")]
    public void MismatchedOrOpenGenericEnumConvertersAreRejected(string declarations)
    {
        GeneratorTestHarness.Run(GeneratorTestHarness.Source(declarations)).AssertRejected();
    }

    [Fact]
    public void InfinitelyExpandingGenericGraphProducesDiagnostic()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record Growing<T>(Growing<List<T>> Next);
            public record RootProps(Growing<int> Value);
            """));
        result.AssertRejected();
    }

    [Fact]
    public async Task PolymorphicContractsEmitDiscriminatedUnions()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
            [JsonDerivedType(typeof(Cat), "cat")]
            [JsonDerivedType(typeof(Dog), "dog")]
            public abstract record Animal(string Name);
            public record Cat(string Name, int Lives) : Animal(Name);
            public record Dog(string Name, bool Good) : Animal(Name);
            public record RootProps(Animal Animal);
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("\"kind\": \"cat\"", ts);
        Assert.Contains("\"kind\": \"dog\"", ts);
        await GeneratorTestHarness.CheckTypeScript(ts);
    }
}
