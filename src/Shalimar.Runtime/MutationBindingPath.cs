using System.Globalization;
using System.Text.Json;

namespace Shalimar;

/// <summary>Matches serializer paths against actual JSON, without guessing punctuation boundaries.</summary>
internal static class MutationBindingPath
{
    internal static string Resolve(JsonElement document, string? serializerPath, CancellationToken token)
    {
        if (string.IsNullOrEmpty(serializerPath) || serializerPath[0] != '$') return "";
        var matches = new HashSet<string>(StringComparer.Ordinal);
        var segments = new List<string>();
        // Bound work for adversarial names with multiple possible segmentations.
        var remaining = 8192;
        var exhausted = false;
        Visit(document, 1);
        return !exhausted && matches.Count == 1 ? matches.Single() : "";

        bool Continue()
        {
            token.ThrowIfCancellationRequested();
            if (matches.Count > 1 || exhausted) return false;
            if (--remaining < 0) { exhausted = true; return false; }
            return true;
        }
        void Visit(JsonElement value, int offset)
        {
            if (!Continue()) return;
            if (offset == serializerPath.Length)
            {
                matches.Add(segments.Count == 0 ? "" : "/" + string.Join('/', segments.Select(segment => segment.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal))));
                return;
            }
            if (value.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in value.EnumerateObject())
                {
                    if (!Continue()) return;
                    var name = property.Name;
                    // ReadStack uses dot/bracket notation. Complete-token comparisons
                    // retain literal punctuation; multiple matches become a root error.
                    Match(property.Value, name, "." + name);
                    Match(property.Value, name, "['" + name + "']");
                    var escaped = name.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);
                    if (escaped != name) Match(property.Value, name, "['" + escaped + "']");
                    Match(property.Value, name, "[" + JsonSerializer.Serialize(name) + "]");
                }
            }
            else if (value.ValueKind == JsonValueKind.Array)
            {
                var index = 0;
                foreach (var item in value.EnumerateArray())
                {
                    if (!Continue()) return;
                    var name = (index++).ToString(CultureInfo.InvariantCulture);
                    Match(item, name, "[" + name + "]");
                }
            }
            void Match(JsonElement child, string name, string candidate)
            {
                if (!Continue() || !serializerPath.AsSpan(offset).StartsWith(candidate, StringComparison.Ordinal)) return;
                segments.Add(name);
                Visit(child, offset + candidate.Length);
                segments.RemoveAt(segments.Count - 1);
            }
        }
    }
}
