using Microsoft.CodeAnalysis;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class WireCompilerCancellationTests
{
    [Fact]
    public void CancellationStopsTraversalAndCachedResolution()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Name);"));
        using var cancellation = new CancellationTokenSource();
        var compiler = new TypeContractCompiler(_ => Assert.Fail("Unexpected diagnostic"), cancellation.Token);
        var root = result.OutputCompilation.GetTypeByMetadataName("RootProps")!;
        Assert.True(compiler.TryCompile(root, Location.None, out _));
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => compiler.TryCompile(root, Location.None, out _));
        Assert.Throws<OperationCanceledException>(() => compiler.EmitTypeScript());
    }

    [Fact]
    public void CancellationDuringMemberTraversalPropagates()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(object First, string Second);"));
        using var cancellation = new CancellationTokenSource();
        var compiler = new TypeContractCompiler(_ => cancellation.Cancel(), cancellation.Token);
        Assert.Throws<OperationCanceledException>(() => compiler.TryCompile(
            result.OutputCompilation.GetTypeByMetadataName("RootProps")!, Location.None, out _));
    }

    [Fact]
    public async Task SharedCollectionClassificationPreservesNullableTypeArguments()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record RootProps(List<string> Required, List<string?> Nullable);
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(new RootProps(new() { "text" }, new() { null }),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("\"required\": Array<string>;", ts);
        Assert.Contains("\"nullable\": Array<string | null>;", ts);
        await GeneratorTestHarness.CheckTypeScript(ts + "\nconst actual: ComponentProps['rootProps'] = " +
            GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize") + ";");
    }

    [Fact]
    public async Task NumericHandlingAndIgnoreModifyOnlyTheOuterWireValue()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record RootProps(
                [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<int?>? Items,
                [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] decimal? Amount,
                [property: JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] double? Special);
            public static class Samples {
                public static string Serialize() => JsonSerializer.Serialize(new RootProps(new() { null, 2 }, null, double.NaN),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var json = GeneratorTestHarness.ExecuteJson(result, "Samples", "Serialize");
        await GeneratorTestHarness.CheckTypeScript(result.TypeScript["shalimar-types.g.ts"] +
            "\nconst actual: ComponentProps['rootProps'] = " + json + ";");
    }
}
