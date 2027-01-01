using System.Text.Json;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class PolymorphicCollectionRegressionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task TaggedCollectionsMatchActualJson(bool dictionary, bool numericTag)
    {
        var collection = dictionary ? "Dictionary<string, int?>" : "List<int?>";
        var initializer = dictionary ? "{ [\"a\"] = 1, [\"b\"] = null }" : "{ 1, null, 2 }";
        var tag = numericTag ? "42" : "\"special\"";
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source($$"""
            [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
            [JsonDerivedType(typeof(SpecialValues), {{tag}})]
            public class Values : {{collection}} { }
            public class SpecialValues : Values { }
            public record RootProps(Values? Values);
            public static class Samples {
                public static string Serialize(int mode) => JsonSerializer.Serialize(
                    new RootProps(mode == 0 ? null : mode == 1 ? new Values {{initializer}} : new SpecialValues {{initializer}}),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        for (var mode = 0; mode < 3; mode++)
        {
            var json = GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize", mode);
            using var document = JsonDocument.Parse(json);
            var value = document.RootElement.GetProperty("values");
            if (mode == 2)
            {
                Assert.Equal(JsonValueKind.Object, value.ValueKind);
                Assert.True(value.TryGetProperty("kind", out _));
                if (!dictionary) Assert.Equal(JsonValueKind.Array, value.GetProperty("$values").ValueKind);
            }
            ts += $"\nconst sample{mode}: ComponentProps['rootProps'] = {json};";
        }
        if (!dictionary)
            ts += "\n// @ts-expect-error A polymorphic collection may be a metadata envelope.\nsample2.values?.map(x => x);";
        await GeneratorTestHarness.CheckTypeScript(ts);
    }

    [Fact]
    public async Task RecursiveTaggedCollectionPreservesNestedEnvelopeAndNullability()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            [JsonDerivedType(typeof(Branch), "branch")]
            public class Tree : List<Tree?> { }
            public class Branch : Tree { }
            public record RootProps(Tree Value);
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(
                    new RootProps(new Branch { null, new Branch { null } }),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var json = GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize");
        await GeneratorTestHarness.CheckTypeScript(result.TypeScript["shalimar-types.g.ts"] +
            "\nconst actual: ComponentProps['rootProps'] = " + json + ";");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DerivedConverterAttributeIsRejectedOnTypesAndProperties(bool onType)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source($$"""
            public sealed class WireAttribute : JsonConverterAttribute {
                public override JsonConverter CreateConverter(Type type) => new WireConverter();
            }
            public sealed class WireConverter : JsonConverter<Value> {
                public override Value Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => new();
                public override void Write(Utf8JsonWriter w, Value v, JsonSerializerOptions o) => w.WriteStringValue("wire");
            }
            {{(onType ? "[Wire]" : "")}}
            public class Value { public int Count { get; set; } = 1; }
            public record RootProps({{(onType ? "" : "[property: Wire]")}} Value Value);
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(new RootProps(new Value()),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertRejected();
        Assert.Contains(result.Diagnostics, d => d.Id == "SHALIMAR103");
        Assert.Equal("{\"value\":\"wire\"}", GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize"));
    }

    [Fact]
    public async Task DictionaryMetadataKeyCollisionIncludesActualParsedValue()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            [JsonDerivedType(typeof(SpecialValues), "special")]
            public class Values : Dictionary<string, int> { }
            public class SpecialValues : Values { }
            public record RootProps(Values Values);
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(
                    new RootProps(new SpecialValues { ["$type"] = 7 }),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var rawJson = GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize");
        var parsedJson = await GeneratorTestHarness.ExecuteTypeScript(
            "console.log(JSON.stringify(JSON.parse(" + JsonSerializer.Serialize(rawJson) + ")));" );
        Assert.Contains("7", parsedJson);
        await GeneratorTestHarness.CheckTypeScript(result.TypeScript["shalimar-types.g.ts"] +
            "\nconst actual: ComponentProps['rootProps'] = " + parsedJson + ";");
    }

    [Theory]
    [InlineData("[JsonConverter(typeof(JsonStringEnumConverter<State>))] public enum State { [JsonStringEnumMemberName(\"\")] Ready } public record RootProps(State Value);")]
    [InlineData("[JsonPolymorphic] public class Values : List<int> {} public record RootProps(Values Value);")]
    [InlineData("[JsonDerivedType(typeof(Middle), \"middle\")] public abstract class Base {} public abstract class Middle : Base {} public record RootProps(Base Value);")]
    public void InvalidPolymorphismMetadataIsRejected(string declarations) =>
        GeneratorTestHarness.Run(GeneratorTestHarness.Source(declarations)).AssertRejected();
}
