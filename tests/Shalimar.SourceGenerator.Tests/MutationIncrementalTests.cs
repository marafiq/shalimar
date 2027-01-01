using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public sealed class MutationIncrementalTests
{
    [Theory]
    [InlineData("public record Request(string Name);", "public record Request(string? Name);", false)]
    [InlineData("public record Request(string Name);", "public record Request([property:JsonPropertyName(\"label\")] string Name);", false)]
    [InlineData("public record Request(string Name);", "public record Request(string Name, int Count = 1);", false)]
    [InlineData("public record Request(string Name); static class Other { public static int Read() => 1; }", "public record Request(string Name); static class Other { public static int Read() => 12345; }", true)]
    public void RetainedDriverMatchesFreshArtifactsForMutationContractEdits(string before, string after, bool cached)
    {
        var parse = new CSharpParseOptions(LanguageVersion.CSharp12);
        var tree = CSharpSyntaxTree.ParseText(MutationContractTests.Source(before), parse, "/contracts.cs");
        var compilation = CSharpCompilation.Create("MutationIncremental", [tree], GeneratorTestHarness.References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ShalimarGenerator().AsSourceGenerator()], parseOptions: parse,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);
        var next = compilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(MutationContractTests.Source(after), parse, "/contracts.cs"));
        driver = driver.RunGenerators(next);
        var retained = driver.GetRunResult();
        GeneratorDriver fresh = CSharpGeneratorDriver.Create([new ShalimarGenerator().AsSourceGenerator()], parseOptions: parse);
        var freshResult = fresh.RunGenerators(next).GetRunResult();
        Assert.Empty(retained.Diagnostics);
        Assert.Equal(freshResult.Results.Single().GeneratedSources.Select(s => s.HintName + s.SourceText), retained.Results.Single().GeneratedSources.Select(s => s.HintName + s.SourceText));
        var reason = retained.Results.Single().TrackedSteps["ContractCompilation"].Single().Outputs.Single().Reason;
        Assert.Equal(cached ? IncrementalStepRunReason.Cached : IncrementalStepRunReason.Modified, reason);
    }

    [Fact]
    public void MutationRegistrationScopeRetainsCapturedGroupReassignments()
    {
        var parse = new CSharpParseOptions(LanguageVersion.CSharp12);
        string Source(string body) => MutationContractTests.Source("public record Request(string Name);", """
            var group = app.MapGroup("/api");
            group.MapMutation<Request,Success,Failure>("save", "/items", (input,http,token) => System.Threading.Tasks.ValueTask.FromResult(MutationResult<Success,Failure>.Success(new Success(true))));
            """ + "void Change(){" + body + "}");
        var tree = CSharpSyntaxTree.ParseText(Source(""), parse);
        var compilation = CSharpCompilation.Create("MutationIncremental", [tree], GeneratorTestHarness.References.Value, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new ShalimarGenerator().AsSourceGenerator()], parseOptions: parse);
        driver = driver.RunGenerators(compilation);
        Assert.Empty(driver.GetRunResult().Diagnostics);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(Source("group = app.MapGroup(\"/other\");"), parse)));
        Assert.Contains(driver.GetRunResult().Diagnostics, d => d.Id == "SHALIMAR101");
        Assert.Empty(driver.GetRunResult().Results.Single().GeneratedSources);
    }
}
