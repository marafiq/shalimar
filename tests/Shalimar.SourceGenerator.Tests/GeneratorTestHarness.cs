using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

internal static class GeneratorTestHarness
{
    internal static readonly Lazy<ImmutableArray<MetadataReference>> References = new(() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(Shalimar.RouteBuilderExtensions).Assembly.Location)
            .Append(typeof(Microsoft.AspNetCore.Builder.WebApplication).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path)).ToImmutableArray<MetadataReference>());

    internal static GeneratorResult Run(string source, bool allowGeneratedReferences = false)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp12);
        var compilation = CSharpCompilation.Create("ContractFixture_" + Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(source, parseOptions)], References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        if (!allowGeneratedReferences)
            Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new ShalimarGenerator().AsSourceGenerator()], parseOptions: parseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var result = driver.GetRunResult();
        Assert.All(result.Results, r => Assert.Null(r.Exception));
        var generated = result.Results.SelectMany(r => r.GeneratedSources)
            .ToDictionary(s => s.HintName, s => s.SourceText.ToString());
        var typescript = new Dictionary<string, string>();
        foreach (var content in generated.Values)
        foreach (var block in Shalimar.MSBuildTasks.ExtractTypeScript.ParseTypeScriptBlocks(content))
            typescript.Add(block.FileName, block.Content);
        return new GeneratorResult(output, diagnostics, generated, typescript);
    }

    internal static string Source(string declarations, string endpoint = "app.MapGet(\"/\", () => \"ok\").AsComponent<RootProps>();") => $$"""
        using System;
        using System.Collections.Generic;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.Http;
        using Shalimar;
        public static class Fixture {
            public static void Map(WebApplication app) {
                {{endpoint}}
            }
        }
        {{declarations}}
        """;

    internal static string ExecuteJson(GeneratorResult result, string typeName, string methodName, params object?[] arguments)
    {
        using var pe = new MemoryStream();
        var emit = result.OutputCompilation.Emit(pe);
        Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));
        pe.Position = 0;
        var context = new AssemblyLoadContext("ContractParity", isCollectible: true);
        try
        {
            var assembly = context.LoadFromStream(pe);
            return (string)assembly.GetType(typeName)!.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, arguments)!;
        }
        finally { context.Unload(); }
    }

    internal static async Task CheckTypeScript(string source)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Shalimar.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var tsc = Path.Combine(root.FullName, "node_modules", "typescript", "bin", "tsc");
        Assert.True(File.Exists(tsc), "Run bun install at the repository root before contract compiler tests.");
        var directory = Path.Combine(root.FullName, "tests", "TestResults", "contracts", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var succeeded = false;
        try
        {
            var path = Path.Combine(directory, "contract.ts");
            await File.WriteAllTextAsync(path, source);
            var start = new ProcessStartInfo("bun") { RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in new[] { tsc, "--strict", "--noEmit", "--skipLibCheck", "--target", "ES2022", "--module", "ESNext", path })
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            try { await process.WaitForExitAsync(timeout.Token); }
            catch { process.Kill(entireProcessTree: true); throw; }
            var output = await stdout + Environment.NewLine + await stderr;
            await File.WriteAllTextAsync(Path.Combine(directory, "compiler.log"), output);
            Assert.True(process.ExitCode == 0, output + "\nArtifacts retained at " + directory);
            succeeded = true;
        }
        finally { if (succeeded) Directory.Delete(directory, recursive: true); }
    }

    internal static async Task<string> ExecuteTypeScript(string source)
    {
        var start = new ProcessStartInfo("bun") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("--eval");
        start.ArgumentList.Add(source);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch { process.Kill(entireProcessTree: true); throw; }
        Assert.True(process.ExitCode == 0, await stderr);
        return (await stdout).Trim();
    }
}

internal sealed record GeneratorResult(Compilation OutputCompilation, ImmutableArray<Diagnostic> Diagnostics,
    Dictionary<string, string> Generated, Dictionary<string, string> TypeScript)
{
    internal void AssertSuccess()
    {
        Assert.Empty(Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(OutputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(OutputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Warning &&
            d.Location.SourceTree?.FilePath.EndsWith(".g.cs", StringComparison.Ordinal) == true));
    }
    internal void AssertRejected()
    {
        Assert.Contains(Diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Id.StartsWith("SHALIMAR", StringComparison.Ordinal));
        Assert.Empty(Generated);
    }
}
