using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Immutable;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class RouteAnalysisTests
{
    [Fact]
    public void SegmentTrieMatchesExhaustiveConflictDetectionAcrossGeneratedCorpus()
    {
        // Every admitted shape up to three segments over this bounded alphabet.
        // Optional/default/catch-all parameters occur only in the terminal position.
        var ordinary = new[] { "a", "A", "b", "$" };
        var terminal = ordinary.Concat(new[] { "?", "=", "*" }).ToArray();
        var examples = new List<string> { "/" };
        var prefixes = new List<string> { "" };
        for (var length = 1; length <= 3; length++)
        {
            examples.AddRange(prefixes.SelectMany(prefix => terminal.Select(last => prefix + "/" + last)));
            prefixes = prefixes.SelectMany(prefix => ordinary.Select(part => prefix + "/" + part)).ToList();
        }
        var contracts = examples.Select(Contract).ToArray();
        var shuffled = contracts.ToArray();
        var random = new Random(731);
        for (var i = shuffled.Length - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }
        foreach (var ordered in new[] { contracts, contracts.Reverse().ToArray(), shuffled })
        {
            var index = new RouteConflictIndex();
            var previous = new List<ComponentContract>();
            foreach (var contract in ordered)
            {
                var expected = previous.Where(p => RouteCompatibility.Overlaps(p, contract) && !RouteCompatibility.HasVerifiedPrecedence(p, contract)).ToArray();
                Assert.Equal(expected, index.AddAndFindConflicts(contract));
                previous.Add(contract);
            }
        }
    }

    [Fact]
    public void DistinctLiteralRoutesDoNotRequirePairwiseIntersection()
    {
        var index = new RouteConflictIndex();
        for (var i = 0; i < 1000; i++) Assert.Empty(index.AddAndFindConflicts(Contract("/api/item" + i)));
        Assert.Equal(0, index.CandidateComparisons);
        var parameterPrefixIndex = new RouteConflictIndex();
        for (var i = 0; i < 1000; i++) Assert.Empty(parameterPrefixIndex.AddAndFindConflicts(Contract("/tenants/$/item" + i)));
        Assert.Equal(0, parameterPrefixIndex.CandidateComparisons);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("group = app.MapGroup(\"/changed\");", false)]
    [InlineData("group.WithMetadata(\"detached\");", false)]
    public void SharedGroupValidationIsConsistentAcrossEveryUse(string change, bool succeeds)
    {
        var source = GeneratorTestHarness.Source("public record RootProps(string Value); public record OtherProps(string Value);",
            "var group = app.MapGroup(\"/api\"); group.MapGet(\"/one\", () => \"ok\").AsComponent<RootProps>(); " + change + " group.MapGet(\"/two\", () => \"ok\").AsComponent<OtherProps>();");
        var result = GeneratorTestHarness.Run(source);
        var session = new RouteCompilationSession(result.OutputCompilation);
        var markers = result.OutputCompilation.SyntaxTrees.First().GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(n => n.Expression is MemberAccessExpressionSyntax a && a.Name.Identifier.ValueText == "AsComponent").ToArray();
        foreach (var marker in markers.Concat(markers.Reverse()))
        {
            var diagnostics = new List<Diagnostic>();
            Assert.Equal(succeeds, session.TryCompile(marker, diagnostics.Add, out var contract));
            if (succeeds) { Assert.NotNull(contract); Assert.Empty(diagnostics); }
            else { Assert.Null(contract); Assert.Single(diagnostics); }
        }
    }

    [Fact]
    public void SameNamedLocalsDoNotShareValidationResults()
    {
        var source = GeneratorTestHarness.Source("public record RootProps(string Value); public record OtherProps(string Value);",
            "{ var group = app.MapGroup(\"/a\"); group.MapGet(\"/one\", () => \"ok\").AsComponent<RootProps>(); } " +
            "{ var group = app.MapGroup(\"/b\"); group.WithMetadata(\"detached\"); group.MapGet(\"/two\", () => \"ok\").AsComponent<OtherProps>(); }");
        var result = GeneratorTestHarness.Run(source);
        var session = new RouteCompilationSession(result.OutputCompilation);
        var markers = result.OutputCompilation.SyntaxTrees.First().GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(n => n.Expression is MemberAccessExpressionSyntax a && a.Name.Identifier.ValueText == "AsComponent").ToArray();
        Assert.True(session.TryCompile(markers[0], _ => { }, out _));
        Assert.False(session.TryCompile(markers[1], _ => { }, out _));
        Assert.True(session.TryCompile(markers[0], _ => { }, out _));
    }

    [Fact]
    public void CancellationInterruptsSessionIndexIntersectionAndEmission()
    {
        var token = new CancellationToken(canceled: true);
        var contract = Contract("/a/$");
        var compilation = CSharpCompilation.Create("Cancelled");
        var session = new RouteCompilationSession(compilation, token);
        var invocation = (InvocationExpressionSyntax)SyntaxFactory.ParseExpression("app.MapGet()");
        Assert.Throws<OperationCanceledException>(() => session.TryCompile(invocation, _ => { }, out _));
        Assert.Throws<OperationCanceledException>(() => new RouteConflictIndex().AddAndFindConflicts(contract, token));
        Assert.Throws<OperationCanceledException>(() => RouteCompatibility.Overlaps(contract, contract, token));
        Assert.Throws<OperationCanceledException>(() => RouteCompatibility.HasVerifiedPrecedence(contract, contract, token));
        Assert.Throws<OperationCanceledException>(() => RouteContractCompiler.EmitCSharpHelper(contract, "Props", token));
        Assert.Throws<OperationCanceledException>(() => RouteContractCompiler.EmitTypeScriptHelper(contract, "props", token));
    }

    private static ComponentContract Contract(string path)
    {
        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select((part, i) =>
            part is "$" or "?" or "=" or "*" ? new RouteSegment(null, new RouteParameter("p" + i, "", part != "$", part == "=" ? "fallback" : null, part == "*" ? 2 : 0)) : new RouteSegment(part, null)).ToImmutableArray();
        // These algorithms consume only path metadata, never props symbols.
        return new ComponentContract(null!, Location.None, path, path, "Features/Test/route.tsx", segments,
            segments.Where(s => s.Parameter != null).Select(s => s.Parameter!).ToImmutableArray());
    }
}
