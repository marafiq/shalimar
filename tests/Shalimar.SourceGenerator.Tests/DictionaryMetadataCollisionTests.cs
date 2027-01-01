using System.Text.Json;
using Xunit;
namespace Shalimar.SourceGenerator.Tests;
public class DictionaryMetadataCollisionTests
{
    [Fact]
    public async Task AbstractDictionaryCannotHideCollisionInUntaggedBaseVariant()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            [JsonDerivedType(typeof(SpecialValues), "special")]
            public abstract class Values : Dictionary<string, int> { }
            public class SpecialValues : Values { }
            public record RootProps(Values Values);
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(
                    new RootProps(new SpecialValues { ["$type"] = 7 }),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var raw = GeneratorTestHarness.ExecuteJson(result,"Samples","Serialize");
        var parsed = await GeneratorTestHarness.ExecuteTypeScript("console.log(JSON.stringify(JSON.parse("+JsonSerializer.Serialize(raw)+")));" );
        Assert.Equal("{\"values\":{\"$type\":7}}", parsed);
        var ts = result.TypeScript["shalimar-types.g.ts"] + "\nconst actual: ComponentProps['rootProps'] = " + parsed + ";";
        ts += "\n// @ts-expect-error Dictionary entry may overwrite metadata.\nconst tag: 'special' = actual.values['$type'];";
        await GeneratorTestHarness.CheckTypeScript(ts);
    }
}
