using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

/// <summary>Every retained-driver result is compared with a fresh semantic compilation.</summary>
public class IncrementalContractTests
{
    private static readonly CSharpParseOptions Parse = new(LanguageVersion.CSharp12);
    private const string Dto = "public record RootProps(string Value);";
    private static string Source(string declarations = Dto) => GeneratorTestHarness.Source(declarations);

    [Theory]
    [InlineData("services.AddShalimar<First>();", "services.AddShalimar<Second>();")]
    [InlineData("services.AddShalimar<First>();", "services.AddShalimar<First>(); services.AddShalimar<Second>();")]
    public void ContextRegistrationChangesInSeparateMethodInvalidate(string before, string after)
    {
        var source = "using Microsoft.Extensions.DependencyInjection; using Shalimar; " +
            "public record First(string Name); public record Second(int Id); " +
            "public static class Registration { public static void Configure(IServiceCollection services) { " + before + " } }";
        var compilation = Create(Source(), source);
        var initial = Run(compilation);
        var retained = Differential(initial, Replace(compilation, 1, source.Replace(before, after)));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void ContextDtoChangesInvalidate()
    {
        const string registration = "using Microsoft.Extensions.DependencyInjection; using Shalimar; " +
            "public static class Registration { public static void Configure(IServiceCollection services) { services.AddShalimar<PageContext>(); } }";
        var compilation = Create(Source(), registration, "public record PageContext(string Name);");
        var initial = Run(compilation);
        var retained = Differential(initial, Replace(compilation, 2, "public record PageContext(int Name);"));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Theory]
    [InlineData("int Unrelated() => 1;", "int Unrelated() => 2;")]
    [InlineData("int Unrelated() => 1;", "int Unrelated() => 123456789;")]
    [InlineData("int Unrelated { get { return 1; } }", "int Unrelated { get { return 123456789; } }")]
    [InlineData("int Unrelated => 1;", "int Unrelated => 123456789;")]
    [InlineData("int Unrelated() { return 1; }", "int Unrelated() { /* moved */ return 100; }")]
    public void UnrelatedExecutableEditsUseCachedContract(string before, string after)
    {
        var compilation = Create(Source(), "public class Noise { " + before + " }");
        var initial = Run(compilation);
        var edited = Replace(compilation, 1, "public class Noise { " + after + " }");
        var retained = Differential(initial, edited);
        AssertCached(retained);
        Assert.Equal(initial.Files, retained.Files);
    }

    [Fact]
    public void CommentsAndWhitespaceAroundDeclarationsAreCached()
    {
        var compilation = Create(Source());
        var initial = Run(compilation);
        var retained = Differential(initial, Replace(compilation, 0, "// new comment\n\n" + Source()));
        AssertCached(retained);
    }

    [Fact]
    public void CachedInvalidContractReportsCurrentTreeAndShiftedSpan()
    {
        // Keep all using directives at the start while placing noise before DTO/registration.
        var before = Source().Replace("public static class Fixture", "public class Noise { public int Method() => 1; }\npublic static class Fixture")
            .Replace(Dto, "public record RootProps(object Value);");
        var compilation = Create(before);
        var initial = Run(compilation);
        Assert.NotEmpty(initial.Diagnostics);
        var edited = Replace(compilation, 0, before.Replace("=> 1;", "=> 123456789;"));
        var retained = Differential(initial, edited);
        AssertCached(retained);
        Assert.All(retained.Diagnostics.Where(d => d.Location.IsInSource), d =>
            Assert.Same(edited.SyntaxTrees.Single(), d.Location.SourceTree));
        Assert.NotEqual(initial.Diagnostics[0].Location.SourceSpan, retained.Diagnostics[0].Location.SourceSpan);
    }

    public static IEnumerable<object[]> RelevantDeclarations()
    {
        yield return [Dto, "public record RootProps(int Value);"];
        yield return [Dto, "public record RootProps(string? Value);"];
        yield return [Dto, "public record RootProps([property: JsonPropertyName(\"renamed\")] string Value);"];
        yield return [Dto, "public record RootProps([property: JsonIgnore] string Value);"];
        yield return ["[JsonConverter(typeof(JsonStringEnumConverter<State>))] public enum State { One } public record RootProps(State Value);",
            "[JsonConverter(typeof(JsonStringEnumConverter<State>))] public enum State { One, Two } public record RootProps(State Value);"];
        yield return ["public record Base(string A); public record RootProps(string A) : Base(A);",
            "public record Base(string A) { public int Added {get;set;} } public record RootProps(string A) : Base(A);"];
        yield return ["public record RootProps(object Value);", Dto];
    }

    [Theory, MemberData(nameof(RelevantDeclarations))]
    public void ReachableDeclarationEditsInvalidate(string before, string after)
    {
        var compilation = Create(Source(before));
        var initial = Run(compilation);
        var retained = Differential(initial, Replace(compilation, 0, Source(after)));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RouteConstantsIncludingCrossFileConstantsInvalidate(bool crossFile)
    {
        var source = GeneratorTestHarness.Source(Dto, "app.MapGet(Paths.Value, () => \"ok\").AsComponent<RootProps>();");
        var declaration = "public static class Paths { public const string Value = \"/before\"; }";
        var compilation = crossFile ? Create(source, declaration) : Create(source + declaration);
        var initial = Run(compilation);
        var index = crossFile ? 1 : 0;
        var retained = Differential(initial, Replace(compilation, index,
            compilation.SyntaxTrees.ElementAt(index).ToString().Replace("/before", "/after")));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AliasAndGlobalUsingChangesInvalidate(bool global)
    {
        var source = Source("public record RootProps(WireValue Value);");
        var alias = (global ? "global " : "") + "using WireValue = System.String;\n";
        var compilation = global ? Create(source, alias) : Create(alias + source);
        var initial = Run(compilation);
        var index = global ? 1 : 0;
        var retained = Differential(initial, Replace(compilation, index,
            compilation.SyntaxTrees.ElementAt(index).ToString().Replace("System.String", "System.Int32")));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CapturedGroupMutationInsideLocalFunctionInvalidates(bool topLevel)
    {
        const string body = "var group = app.MapGroup(\"/a\"); void Change() { } group.MapGet(\"/\", () => \"ok\").AsComponent<RootProps>();";
        var source = topLevel
            ? "using Microsoft.AspNetCore.Builder; using Shalimar; var app = WebApplication.Create(); " + body + Dto
            : GeneratorTestHarness.Source(Dto, body);
        var compilation = Create(source);
        if (topLevel) compilation = compilation.WithOptions(compilation.Options.WithOutputKind(OutputKind.ConsoleApplication));
        var initial = Run(compilation);
        Assert.Empty(initial.Diagnostics);
        var retained = Differential(initial, Replace(compilation, 0, source.Replace("void Change() { }", "void Change() { group = app.MapGroup(\"/b\"); }")));
        AssertRecompiled(retained);
        Assert.Contains(retained.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(retained.Files);
    }

    [Theory]
    [InlineData("public Fixture() { MARKER; }")]
    [InlineData("public static Fixture operator +(Fixture a, Fixture b) { MARKER; return a; }")]
    [InlineData("public int Value { get { MARKER; return 1; } }")]
    [InlineData("public object Value => MARKER;")]
    [InlineData("public object Value { get; } = MARKER;")]
    [InlineData("public void Register() { void Local() { MARKER; } Local(); }")]
    public void MarkersInAllExecutableContextsRemainRelevant(string container)
    {
        const string marker = "app.MapGet(\"/before\", () => \"ok\").AsComponent<RootProps>()";
        var source = "using Microsoft.AspNetCore.Builder; using Shalimar; public class Fixture { static WebApplication app = WebApplication.Create(); " +
            container.Replace("MARKER", marker) + " } " + Dto;
        var compilation = Create(source);
        var initial = Run(compilation);
        Assert.Empty(initial.Diagnostics);
        var retained = Differential(initial, Replace(compilation, 0, source.Replace("/before", "/after")));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void NullableCompilationOptionsInvalidate()
    {
        var compilation = Create(Source()).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Disable));
        var initial = Run(compilation);
        var retained = Differential(initial, compilation.WithOptions(compilation.Options.WithNullableContextOptions(NullableContextOptions.Enable)));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void PreprocessorSymbolChangesInvalidate()
    {
        var source = Source("""
            #if INTEGER
            public record RootProps(int Value);
            #else
            public record RootProps(string Value);
            #endif
            """);
        var compilation = Create(source);
        var initial = Run(compilation);
        var options = Parse.WithPreprocessorSymbols("INTEGER");
        var edited = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(source, options, "file0.cs"));
        var retained = Differential(initial with { Driver = initial.Driver.WithUpdatedParseOptions(options) }, edited);
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void NullableDirectivesMovingIntoOmittedBodiesStillInvalidate()
    {
        var source = Source().Replace("public static class Fixture", "public class Noise { public void Method() {\n#nullable disable\n} }\npublic static class Fixture");
        var compilation = Create(source);
        var initial = Run(compilation);
        var after = source.Replace("#nullable disable\n", "") + "\n#nullable disable\n";
        var retained = Differential(initial, Replace(compilation, 0, after));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void DeclarationMovingAcrossStationaryDirectiveInvalidates()
    {
        const int directivePosition = 200;
        const string directive = "#nullable disable\n";
        var before = new string(' ', directivePosition) + directive + Dto;
        var prefix = Dto + "\n";
        var after = prefix + new string(' ', directivePosition - prefix.Length) + directive;
        Assert.Equal(before.IndexOf('#'), after.IndexOf('#'));
        var compilation = Create(Source().Replace(Dto, ""), before);
        var initial = Run(compilation);
        var retained = Differential(initial, Replace(compilation, 1, after));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void LineDirectiveMappingsFollowCurrentCompilation()
    {
        var source = Source("#line 200 \"contract-a.cs\"\npublic record RootProps(object Value);");
        var compilation = Create(source);
        var initial = Run(compilation);
        Assert.NotEmpty(initial.Diagnostics);
        var retained = Differential(initial, Replace(compilation, 0,
            source.Replace("#line 200 \"contract-a.cs\"", "#line 900 \"contract-b.cs\"")));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Diagnostics[0].Location.GetMappedLineSpan(), retained.Diagnostics[0].Location.GetMappedLineSpan());
    }

    [Fact]
    public void AddingRemovingAndReorderingTreesMatchFreshResults()
    {
        var compilation = Create(Source(), "public class Noise { public int Method() => 1; }");
        var initial = Run(compilation);
        var extra = CSharpSyntaxTree.ParseText("public class Extra { }", Parse, "extra.cs");
        var added = Differential(initial, compilation.AddSyntaxTrees(extra));
        var removed = Differential(added, compilation);
        Assert.Equal(initial.Files, removed.Files);
        var reordered = compilation.RemoveAllSyntaxTrees().AddSyntaxTrees(compilation.SyntaxTrees.Reverse());
        var retained = Differential(removed, reordered);
        Assert.Equal(initial.Files, retained.Files);
    }

    [Fact]
    public void MalformedSyntaxChangesUseConservativeFallback()
    {
        var source = Source().Replace("public static class Fixture", "public class Noise { int Value() { return 1 + ; } } public static class Fixture");
        var compilation = Create(source);
        var initial = Run(compilation, validateInput: false);
        var retained = Differential(initial, Replace(compilation, 0, source.Replace("1 + ;", "2 + ;")), validateInput: false);
        AssertRecompiled(retained);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingMetadataWithSameIdentityAndPathInvalidates(bool samePath)
    {
        var before = Library("public record Value(string Text);");
        var after = Library("public record Value(int Text);");
        var path = samePath ? "/virtual/contracts.dll" : null;
        var reference = MetadataReference.CreateFromImage(before, filePath: path);
        var compilation = Create(Source("public record RootProps(Value Value);")).AddReferences(reference);
        var initial = Run(compilation);
        var edited = compilation.ReplaceReference(reference, MetadataReference.CreateFromImage(after, filePath: path));
        var retained = Differential(initial, edited);
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void ReferenceAliasReplacementIsObserved()
    {
        var bytes = Library("namespace Lib { public record Value(string Text); }");
        var reference = MetadataReference.CreateFromImage(bytes, new MetadataReferenceProperties(aliases: ["first"]));
        var source = "extern alias first;\n" + Source("public record RootProps(first::Lib.Value Value);");
        var compilation = Create(source).AddReferences(reference);
        var initial = Run(compilation);
        var edited = Replace(compilation, 0, source.Replace("first", "second"))
            .ReplaceReference(reference, MetadataReference.CreateFromImage(bytes, new MetadataReferenceProperties(aliases: ["second"])));
        var retained = Differential(initial, edited);
        AssertRecompiled(retained);
        Assert.Equal(initial.Files, retained.Files);
    }

    [Fact]
    public void LocalRouteConstantEditInvalidates()
    {
        var source = GeneratorTestHarness.Source(Dto,
            "const string path = \"/before\"; app.MapGet(path, () => \"ok\").AsComponent<RootProps>();");
        var compilation = Create(source);
        var initial = Run(compilation);
        var retained = Differential(initial, Replace(compilation, 0, source.Replace("/before", "/after")));
        AssertRecompiled(retained);
        Assert.NotEqual(initial.Files, retained.Files);
    }

    [Fact]
    public void ReorderingMultipleRegistrationsPreservesArtifactBytes()
    {
        var second = Source().Replace("Fixture", "SecondFixture").Replace("RootProps", "SecondProps")
            .Replace("MapGet(\"/\"", "MapGet(\"/second\"");
        var compilation = Create(Source(), second);
        var initial = Run(compilation);
        Assert.Empty(initial.Diagnostics);
        var reordered = compilation.RemoveAllSyntaxTrees().AddSyntaxTrees(compilation.SyntaxTrees.Reverse());
        var retained = Differential(initial, reordered);
        Assert.Equal(initial.Files, retained.Files);
    }

    [Fact]
    public void MetadataAliasOnlyReplacementCannotUseCachedContract()
    {
        var bytes = Library("namespace Lib { public record Value(string Text); }");
        var reference = MetadataReference.CreateFromImage(bytes, new MetadataReferenceProperties(aliases: ["first"]));
        var compilation = Create("extern alias first;\n" + Source("public record RootProps(first::Lib.Value Value);"))
            .AddReferences(reference);
        var initial = Run(compilation);
        var edited = compilation.ReplaceReference(reference,
            MetadataReference.CreateFromImage(bytes, new MetadataReferenceProperties(aliases: ["second"])));
        var retained = Differential(initial, edited, validateInput: false);
        AssertRecompiled(retained);
        Assert.NotEmpty(edited.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(retained.Files);
    }

    [Fact]
    public void CancelledDriverRunCanRecoverOnNextValidCompilation()
    {
        var compilation = Create(Source());
        var initial = Run(compilation);
        var edited = Replace(compilation, 0, Source("public record RootProps(int Value);"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => initial.Driver.RunGenerators(edited, cancellation.Token));
        var retained = Differential(initial, edited);
        AssertRecompiled(retained);
        Assert.NotEmpty(retained.Files);
    }

    private static CSharpCompilation Create(params string[] sources) => CSharpCompilation.Create("IncrementalFixture",
        sources.Select((source, i) => CSharpSyntaxTree.ParseText(source, Parse, $"file{i}.cs")),
        GeneratorTestHarness.References.Value,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    private static CSharpCompilation Replace(CSharpCompilation compilation, int index, string source)
    {
        var old = compilation.SyntaxTrees.ElementAt(index);
        return compilation.ReplaceSyntaxTree(old, CSharpSyntaxTree.ParseText(source, (CSharpParseOptions)old.Options, old.FilePath));
    }

    private static Observation Run(CSharpCompilation compilation, GeneratorDriver? driver = null, bool validateInput = true)
    {
        if (validateInput) Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        driver ??= CSharpGeneratorDriver.Create([new ShalimarGenerator().AsSourceGenerator()],
            parseOptions: (CSharpParseOptions)compilation.SyntaxTrees.First().Options,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var run = driver.GetRunResult();
        Assert.All(run.Results, result => Assert.Null(result.Exception));
        if (validateInput) Assert.Empty(output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error && !d.Id.StartsWith("SHALIMAR", StringComparison.Ordinal)));
        var files = run.Results.SelectMany(r => r.GeneratedSources).OrderBy(s => s.HintName, StringComparer.Ordinal)
            .Select(s => s.HintName + "\n" + s.SourceText).ToArray();
        return new Observation(driver, files, diagnostics);
    }

    private static Observation Differential(Observation initial, CSharpCompilation edited, bool validateInput = true)
    {
        var retained = Run(edited, initial.Driver, validateInput);
        var fresh = Run(edited, validateInput: validateInput);
        Assert.Equal(fresh.Files, retained.Files);
        static string Key(Diagnostic d) => $"{d.Id}|{d.Severity}|{d.GetMessage()}|{d.Location.SourceTree?.FilePath}|{d.Location.SourceSpan}|{d.Location.GetLineSpan()}|{d.Location.GetMappedLineSpan()}";
        Assert.Equal(fresh.Diagnostics.Select(Key), retained.Diagnostics.Select(Key));
        Assert.All(retained.Diagnostics.Where(d => d.Location.IsInSource), d => Assert.Contains(d.Location.SourceTree, edited.SyntaxTrees));
        return retained;
    }

    private static void AssertCached(Observation result) => Assert.All(
        result.Driver.GetRunResult().Results.Single().TrackedSteps["ContractCompilation"].SelectMany(s => s.Outputs),
        output => Assert.Equal(IncrementalStepRunReason.Cached, output.Reason));
    private static void AssertRecompiled(Observation result) => Assert.All(
        result.Driver.GetRunResult().Results.Single().TrackedSteps["ContractCompilation"].SelectMany(s => s.Outputs),
        output => Assert.NotEqual(IncrementalStepRunReason.Cached, output.Reason));

    private static byte[] Library(string source)
    {
        var compilation = CSharpCompilation.Create("ExternalContracts", [CSharpSyntaxTree.ParseText(source, Parse)],
            GeneratorTestHarness.References.Value, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        Assert.True(emit.Success, string.Join("\n", emit.Diagnostics));
        return stream.ToArray();
    }
    private sealed record Observation(GeneratorDriver Driver, string[] Files, ImmutableArray<Diagnostic> Diagnostics);
}
