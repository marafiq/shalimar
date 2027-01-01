using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Shalimar.SourceGenerator;

/// <summary>
/// Contract inputs independent of unrelated executable bodies. The original compilation
/// is bound only when this value changes. Relevant declaration changes conservatively
/// recompile the complete contract set, including cross-file DTO and constant references.
/// </summary>
internal sealed class ContractInput
{
    internal Compilation Compilation { get; }
    internal ImmutableArray<TreeShape> Trees { get; }
    private ContractInput(Compilation compilation, ImmutableArray<TreeShape> trees)
    { Compilation = compilation; Trees = trees; }

    internal static ContractInput Create(Compilation compilation,
        ConditionalWeakTable<SyntaxTree, TreeShape> cache, CancellationToken token)
    {
        var trees = ImmutableArray.CreateBuilder<TreeShape>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            token.ThrowIfCancellationRequested();
            trees.Add(cache.GetValue(tree, key => TreeShape.Create(key, token)));
        }
        return new ContractInput(compilation, trees.ToImmutable());
    }

    internal static bool IsMarker(SyntaxNode node) => node is InvocationExpressionSyntax invocation &&
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText is "AsComponent" or "AddShalimar" or "MapMutation",
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText is "AsComponent" or "AddShalimar" or "MapMutation",
            SimpleNameSyntax name => name.Identifier.ValueText is "AsComponent" or "AddShalimar" or "MapMutation",
            _ => false
        };

    internal sealed class Comparer : IEqualityComparer<ContractInput>
    {
        internal static readonly Comparer Instance = new();
        public bool Equals(ContractInput? left, ContractInput? right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left is null || right is null || left.Compilation.AssemblyName != right.Compilation.AssemblyName ||
                !left.Compilation.Options.Equals(right.Compilation.Options) || left.Trees.Length != right.Trees.Length)
                return false;
            // Identity detects replaced in-memory metadata and alias changes. A matching
            // reference file path alone does not establish identical assembly contents.
            if (!left.Compilation.References.SequenceEqual(right.Compilation.References)) return false;
            for (var i = 0; i < left.Trees.Length; i++)
            {
                var a = left.Trees[i]; var b = right.Trees[i];
                if (!ReferenceEquals(a, b) && (a.Path != b.Path || !a.Options.Equals(b.Options) || a.Key != b.Key)) return false;
            }
            return true;
        }
        public int GetHashCode(ContractInput input) => 0;
    }

    internal sealed class TreeShape
    {
        internal string Path { get; }
        internal ParseOptions Options { get; }
        internal string Key { get; }
        private TreeShape(SyntaxTree tree, string key)
        { Path = tree.FilePath; Options = tree.Options; Key = key; }

        internal static TreeShape Create(SyntaxTree tree, CancellationToken token)
        {
            var root = tree.GetRoot(token);
            // Incomplete editor syntax must not be projected: preserve skipped tokens
            // and parser recovery details as well as ordinary declarations.
            if (root.ContainsDiagnostics || root is not CompilationUnitSyntax)
                return new TreeShape(tree, "full:" + root.ToFullString());

            var retainedBodies = new HashSet<SyntaxNode>();
            foreach (var node in root.DescendantNodes())
            {
                token.ThrowIfCancellationRequested();
                if (!IsMarker(node)) continue;
                foreach (var ancestor in node.Ancestors()) retainedBodies.Add(ancestor);
            }
            var writer = new ShapeWriter(retainedBodies, token, root.ContainsDirectives);
            writer.Visit(root);
            // Directives inside omitted bodies can change later declarations. Retain
            // text AND position, conservatively invalidating when directives move.
            foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
            {
                token.ThrowIfCancellationRequested();
                if (!trivia.IsDirective) continue;
                // Absolute offsets alone are insufficient: whitespace can move a
                // declaration across a directive while leaving the directive's offset
                // unchanged. Its position in the retained token stream is semantic.
                writer.Key.Append('@').Append(trivia.SpanStart).Append(':')
                    .Append(writer.TokensBefore(trivia.SpanStart)).Append(':');
                writer.Append(trivia.RawKind, trivia.ToFullString());
            }
            return new TreeShape(tree, writer.Key.ToString());
        }
    }

    private sealed class ShapeWriter(HashSet<SyntaxNode> retained, CancellationToken token, bool trackPositions)
        : CSharpSyntaxWalker(SyntaxWalkerDepth.Token)
    {
        internal StringBuilder Key { get; } = new();
        private readonly List<int>? _tokenStarts = trackPositions ? new List<int>() : null;
        public override void Visit(SyntaxNode? node)
        {
            token.ThrowIfCancellationRequested();
            if (node is null) return;
            if (node is BlockSyntax or ArrowExpressionClauseSyntax &&
                node.Parent is BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or PropertyDeclarationSyntax or IndexerDeclarationSyntax &&
                !retained.Contains(node))
            {
                // Never independently omit local-function bodies: they can mutate
                // captured route receivers in a retained registration scope.
                _tokenStarts?.Add(node.SpanStart);
                Append(node.RawKind, "body");
                return;
            }
            base.Visit(node);
        }
        public override void VisitToken(SyntaxToken value)
        {
            _tokenStarts?.Add(value.SpanStart);
            Append(value.RawKind, value.Text);
        }
        internal int TokensBefore(int position)
        {
            var low = 0;
            var starts = _tokenStarts ?? throw new InvalidOperationException("Directive positions were not collected.");
            var high = starts.Count;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (starts[middle] < position) low = middle + 1;
                else high = middle;
            }
            return low;
        }
        internal void Append(int kind, string text) => Key.Append(kind).Append(':').Append(text.Length).Append(':').Append(text).Append(';');
    }
}
