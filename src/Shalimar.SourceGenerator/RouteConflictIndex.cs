using System.Threading;

namespace Shalimar.SourceGenerator;

/// <summary>
/// Segment-language trie. Optional terminal parameters insert both epsilon and
/// wildcard alternatives; catch-alls accept every suffix from their node. Candidate
/// intersections are exact-checked and returned in insertion order for stable diagnostics.
/// </summary>
internal sealed class RouteConflictIndex
{
    private sealed class Node
    {
        internal readonly Dictionary<string, Node> Literals = new(StringComparer.OrdinalIgnoreCase);
        internal Node? Parameter;
        internal readonly List<int> Routes = new();
        internal readonly List<int> CatchAll = new();
    }
    private readonly Node _root = new();
    private readonly List<ComponentContract> _contracts = new();
    internal int CandidateComparisons { get; private set; }

    internal IReadOnlyList<ComponentContract> AddAndFindConflicts(ComponentContract contract, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var candidates = new HashSet<int>();
        var pending = new Stack<(Node Node, int Position)>();
        pending.Push((_root, 0));
        while (pending.Count != 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (node, position) = pending.Pop();
            candidates.UnionWith(node.CatchAll);
            if (position == contract.Segments.Length) { candidates.UnionWith(node.Routes); continue; }
            var segment = contract.Segments[position];
            if (segment.Parameter?.CatchAll > 0)
            {
                CollectSubtree(node, candidates, cancellationToken);
                continue;
            }
            if (segment.Parameter?.Optional == true) pending.Push((node, position + 1));
            if (node.Parameter != null) pending.Push((node.Parameter, position + 1));
            if (segment.Parameter != null)
            {
                foreach (var child in node.Literals.Values) pending.Push((child, position + 1));
            }
            else if (node.Literals.TryGetValue(segment.Literal!, out var child)) pending.Push((child, position + 1));
        }
        var conflicts = new List<ComponentContract>();
        foreach (var candidate in candidates.OrderBy(id => id))
        {
            cancellationToken.ThrowIfCancellationRequested();
            CandidateComparisons++;
            var previous = _contracts[candidate];
            if (RouteCompatibility.Overlaps(previous, contract, cancellationToken) &&
                !RouteCompatibility.HasVerifiedPrecedence(previous, contract, cancellationToken)) conflicts.Add(previous);
        }
        Insert(contract, _contracts.Count, cancellationToken);
        _contracts.Add(contract);
        return conflicts;
    }

    private static void CollectSubtree(Node start, HashSet<int> candidates, CancellationToken token)
    {
        var pending = new Stack<Node>();
        pending.Push(start);
        while (pending.Count != 0)
        {
            token.ThrowIfCancellationRequested();
            var node = pending.Pop();
            candidates.UnionWith(node.Routes);
            candidates.UnionWith(node.CatchAll);
            if (node.Parameter != null) pending.Push(node.Parameter);
            foreach (var child in node.Literals.Values) pending.Push(child);
        }
    }

    private void Insert(ComponentContract contract, int id, CancellationToken token)
    {
        // Check cancellation before mutation; only terminal alternatives publish IDs.
        // A cancelled insertion leaves at most empty nodes, never a dangling route ID.
        var node = _root;
        foreach (var segment in contract.Segments)
        {
            token.ThrowIfCancellationRequested();
            if (segment.Parameter?.CatchAll > 0) { node.CatchAll.Add(id); return; }
            if (segment.Parameter != null)
            {
                if (segment.Parameter.Optional)
                {
                    node.Parameter ??= new Node();
                    node.Routes.Add(id);
                    node.Parameter.Routes.Add(id);
                    return;
                }
                node.Parameter ??= new Node();
                node = node.Parameter;
            }
            else
            {
                if (!node.Literals.TryGetValue(segment.Literal!, out var child)) node.Literals.Add(segment.Literal!, child = new Node());
                node = child;
            }
        }
        node.Routes.Add(id);
    }
}
