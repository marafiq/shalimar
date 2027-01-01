using System.Threading;
namespace Shalimar.SourceGenerator;

/// <summary>
/// Checks intersection of the path languages admitted by the client router. Constraints
/// intentionally do not narrow this language: the client matcher cannot enforce them.
/// Overlapping languages require a narrow verified precedence rule; otherwise they
/// are rejected. Distinct literals still prove routes disjoint.
/// </summary>
internal static class RouteCompatibility
{
    // Narrow precedence proofs only: identical unconstrained prefix followed by a
    // literal vs parameter, or a required parameter vs catch-all. More complex
    // rankings require new real-router parity proofs before they can be admitted.
    internal static bool HasVerifiedPrecedence(ComponentContract left, ComponentContract right, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (left.Segments.Length == 0 || left.Segments.Length != right.Segments.Length ||
            left.Parameters.Any(p => p.Kind.Length != 0) || right.Parameters.Any(p => p.Kind.Length != 0)) return false;
        var last = left.Segments.Length - 1;
        for (var i = 0; i < last; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var a = left.Segments[i]; var b = right.Segments[i];
            if (a.Parameter == null && b.Parameter == null)
            {
                if (!string.Equals(a.Literal, b.Literal, StringComparison.OrdinalIgnoreCase)) return false;
            }
            else if (a.Parameter == null || b.Parameter == null || a.Parameter.Optional || b.Parameter.Optional) return false;
        }
        var x = left.Segments[last].Parameter; var y = right.Segments[last].Parameter;
        if ((x == null) != (y == null)) return true;
        return x != null && y != null &&
            (x.CatchAll != 0 && !y.Optional || y.CatchAll != 0 && !x.Optional);
    }

    internal static bool Overlaps(ComponentContract left, ComponentContract right, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // A position is an NFA state. Optional segments have an epsilon transition;
        // terminal catch-alls additionally consume arbitrary segments without advancing.
        // The product has at most (left.Length + 1) * (right.Length + 1) states.
        var pending = new Queue<(int Left, int Right)>();
        var visited = new HashSet<(int Left, int Right)>();
        pending.Enqueue((0, 0));
        while (pending.Count != 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var state = pending.Dequeue();
            if (!visited.Add(state)) continue;
            var leftEnd = state.Left == left.Segments.Length;
            var rightEnd = state.Right == right.Segments.Length;
            if (leftEnd && rightEnd) return true;
            var a = leftEnd ? null : left.Segments[state.Left];
            var b = rightEnd ? null : right.Segments[state.Right];
            if (a?.Parameter?.Optional == true) pending.Enqueue((state.Left + 1, state.Right));
            if (b?.Parameter?.Optional == true) pending.Enqueue((state.Left, state.Right + 1));
            if (a == null || b == null) continue;
            if (a.Parameter == null && b.Parameter == null &&
                !string.Equals(a.Literal, b.Literal, StringComparison.OrdinalIgnoreCase)) continue;
            pending.Enqueue((a.Parameter?.CatchAll > 0 ? state.Left : state.Left + 1,
                b.Parameter?.CatchAll > 0 ? state.Right : state.Right + 1));
        }
        return false;
    }
}
