using System.Collections.ObjectModel;
using System.Collections.Frozen;
using System.Text.Json;

namespace Shalimar;

/// <summary>Assembly-owned generated mutation contracts.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class MutationCatalogAttribute(Type catalogType) : Attribute
{
    public Type CatalogType { get; } = catalogType;
}

public interface IMutationCatalog
{
    IReadOnlyList<MutationContract> Contracts { get; }
}

public sealed record MutationContract(string OperationName, string Route, Type RequestType,
    Type SuccessType, Type ErrorType, MutationInputSchema Input);

/// <summary>Immutable structural contract, generated from the same input graph as TypeScript.</summary>
public sealed class MutationInputSchema
{
    private readonly MutationSchemaNode _root;
    private readonly IReadOnlyDictionary<string, MutationSchemaNode> _definitions;

    public MutationInputSchema(MutationSchemaNode root, IReadOnlyDictionary<string, MutationSchemaNode> definitions)
    {
        _root = root;
        _definitions = FreezeDefinitions(definitions);
    }

    public static IReadOnlyDictionary<string, MutationSchemaNode> FreezeDefinitions(IReadOnlyDictionary<string, MutationSchemaNode> definitions) =>
        definitions is FrozenDictionary<string, MutationSchemaNode> ? definitions : definitions.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Checks structure before deserialization. Scalar formats and CLR ranges remain the serializer's responsibility.</summary>
    public IReadOnlyList<MutationValidationError> Validate(JsonElement value, CancellationToken cancellationToken = default)
    {
        var errors = new List<MutationValidationError>();
        Check(_root, value, new List<PathSegment>(), errors, cancellationToken, true);
        return errors;
    }

    // MutationRuntime alone calls this after parsing with AllowDuplicateProperties=false.
    // Public callers may supply permissively parsed JSON and must use Validate instead.
    internal IReadOnlyList<MutationValidationError> ValidateParsed(JsonElement value, CancellationToken token = default)
    {
        var errors = new List<MutationValidationError>();
        Check(_root, value, new List<PathSegment>(), errors, token, false);
        return errors;
    }
    private readonly record struct PathSegment(string? Name, int Index = 0);
    private static string Pointer(List<PathSegment> path)
    {
        if (path.Count == 0) return "";
        var text = new System.Text.StringBuilder();
        foreach (var part in path)
        {
            text.Append('/');
            if (part.Name == null) text.Append(part.Index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            else foreach (var ch in part.Name)
                if (ch == '~') text.Append("~0");
                else if (ch == '/') text.Append("~1");
                else text.Append(ch);
        }
        return text.ToString();
    }
    private static string Pointer(List<PathSegment> path, string name)
    {
        path.Add(new(name));
        var result = Pointer(path);
        path.RemoveAt(path.Count - 1);
        return result;
    }

    private static void CheckDuplicates(JsonElement value, List<PathSegment> path, List<MutationValidationError> errors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (errors.Count >= 64) return;
        if (value.ValueKind == JsonValueKind.Object)
        {
            HashSet<string>? names = null;
            foreach (var property in value.EnumerateObject())
            {
                if (errors.Count >= 64) break;
                var name = property.Name;
                path.Add(new(name));
                if (!(names ??= new(StringComparer.Ordinal)).Add(name)) errors.Add(new(Pointer(path), "duplicate", "Duplicate JSON property."));
                else CheckDuplicates(property.Value, path, errors, token);
                path.RemoveAt(path.Count - 1);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                if (errors.Count >= 64) break;
                path.Add(new(null, index++));
                CheckDuplicates(item, path, errors, token);
                path.RemoveAt(path.Count - 1);
            }
        }
    }

    private bool CompatibleKind(MutationSchemaNode node, JsonValueKind kind)
    {
        if (node.Kind == MutationSchemaKind.Reference && _definitions.TryGetValue(node.Text!, out var definition)) return CompatibleKind(definition, kind);
        if (node.Kind is MutationSchemaKind.Union or MutationSchemaKind.TaggedUnion) return node.Children.Any(child => CompatibleKind(child, kind));
        return node.Kind switch
        {
            MutationSchemaKind.Any => true,
            MutationSchemaKind.String or MutationSchemaKind.StringLiteral => kind == JsonValueKind.String,
            MutationSchemaKind.Number or MutationSchemaKind.NumberLiteral => kind == JsonValueKind.Number,
            MutationSchemaKind.Boolean => kind is JsonValueKind.True or JsonValueKind.False,
            MutationSchemaKind.Null => kind == JsonValueKind.Null,
            MutationSchemaKind.Array => kind == JsonValueKind.Array,
            MutationSchemaKind.Object or MutationSchemaKind.Map => kind == JsonValueKind.Object,
            _ => false
        };
    }

    private void Check(MutationSchemaNode node, JsonElement value, List<PathSegment> path, List<MutationValidationError> errors, CancellationToken token, bool duplicates)
    {
        token.ThrowIfCancellationRequested();
        if (errors.Count >= 64) return;
        if (node.Kind == MutationSchemaKind.Reference)
        {
            if (!_definitions.TryGetValue(node.Text!, out var definition)) throw new InvalidOperationException("Generated mutation schema references an absent definition.");
            Check(definition, value, path, errors, token, duplicates);
            return;
        }
        if (node.Kind == MutationSchemaKind.TaggedUnion)
        {
            if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty(node.Text!, out var discriminator))
            {
                var key = discriminator.ValueKind == JsonValueKind.String ? "s:" + discriminator.GetString()
                    : discriminator.ValueKind == JsonValueKind.Number && discriminator.TryGetInt32(out var tag) ? "n:" + tag.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
                if (key == null || !node.TaggedVariants.TryGetValue(key, out var selected))
                    errors.Add(new(Pointer(path, node.Text!), "discriminator", "Unknown or invalid type discriminator."));
                else Check(selected, value, path, errors, token, duplicates);
            }
            else if (node.UntaggedVariant != null) Check(node.UntaggedVariant, value, path, errors, token, duplicates);
            else errors.Add(new(Pointer(path, node.Text!), "required", "A type discriminator is required."));
            return;
        }
        if (node.Kind == MutationSchemaKind.Union)
        {
            List<MutationValidationError>? best = null;
            MutationSchemaNode? compatible = null;
            var compatibleCount = 0;
            foreach (var child in node.Children)
            {
                token.ThrowIfCancellationRequested();
                if (CompatibleKind(child, value.ValueKind)) { compatible = child; compatibleCount++; }
            }
            if (compatibleCount == 1)
            {
                Check(compatible!, value, path, errors, token, duplicates);
                return;
            }
            var hasCompatibleKind = compatibleCount > 0;
            foreach (var variant in node.Children)
            {
                if (hasCompatibleKind && !CompatibleKind(variant, value.ValueKind)) continue;
                var candidate = new List<MutationValidationError>();
                Check(variant, value, path, candidate, token, duplicates);
                if (candidate.Count == 0) return;
                if (best == null || candidate.Count < best.Count) best = candidate;
            }
            errors.AddRange((best ?? [new(Pointer(path), "type", "Value does not match a supported input shape.")]).Take(64 - errors.Count));
            return;
        }
        var valid = node.Kind switch
        {
            MutationSchemaKind.Any => true,
            MutationSchemaKind.String => value.ValueKind == JsonValueKind.String,
            MutationSchemaKind.Number => value.ValueKind == JsonValueKind.Number,
            MutationSchemaKind.Boolean => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            MutationSchemaKind.Null => value.ValueKind == JsonValueKind.Null,
            MutationSchemaKind.Array => value.ValueKind == JsonValueKind.Array,
            MutationSchemaKind.Object or MutationSchemaKind.Map => value.ValueKind == JsonValueKind.Object,
            MutationSchemaKind.StringLiteral => value.ValueKind == JsonValueKind.String && value.GetString() == node.Text,
            MutationSchemaKind.NumberLiteral => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) && number == decimal.Parse(node.Text!, System.Globalization.CultureInfo.InvariantCulture),
            _ => false
        };
        if (!valid)
        {
            errors.Add(new(Pointer(path), "type", "Value does not match the declared input type."));
            return;
        }
        if (node.Kind == MutationSchemaKind.Any)
        {
            if (duplicates) CheckDuplicates(value, path, errors, token);
        }
        else if (node.Kind == MutationSchemaKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                if (errors.Count >= 64) break;
                path.Add(new(null, index++));
                Check(node.Children[0], item, path, errors, token, duplicates);
                path.RemoveAt(path.Count - 1);
            }
        }
        else if (node.Kind is MutationSchemaKind.Object or MutationSchemaKind.Map)
        {
            ulong seenMask = 0;
            HashSet<string>? seenNames = null;
            var compact = node.IndexedProperties.Count <= 64;
            foreach (var property in value.EnumerateObject())
            {
                token.ThrowIfCancellationRequested();
                if (errors.Count >= 64) break;
                var name = property.Name;
                path.Add(new(name));
                if (node.IndexedProperties.TryGetValue(name, out var indexed))
                {
                    bool first;
                    if (compact)
                    {
                        var bit = 1UL << indexed.Index;
                        first = (seenMask & bit) == 0;
                        seenMask |= bit;
                    }
                    else first = (seenNames ??= new(StringComparer.Ordinal)).Add(name);
                    if (duplicates && !first) errors.Add(new(Pointer(path), "duplicate", "Duplicate JSON property."));
                    else Check(indexed.Property.Type, property.Value, path, errors, token, duplicates);
                }
                else if (duplicates && !(seenNames ??= new(StringComparer.Ordinal)).Add(name)) errors.Add(new(Pointer(path), "duplicate", "Duplicate JSON property."));
                else if (node.Kind == MutationSchemaKind.Map) Check(node.Children[0], property.Value, path, errors, token, duplicates);
                else errors.Add(new(Pointer(path), "unknown", "Unknown JSON property."));
                path.RemoveAt(path.Count - 1);
            }
            foreach (var required in node.RequiredProperties)
            {
                token.ThrowIfCancellationRequested();
                if (errors.Count >= 64) break;
                var present = compact ? (seenMask & (1UL << required.Index)) != 0 : seenNames?.Contains(required.Property.Name) == true;
                if (!present) errors.Add(new(Pointer(path, required.Property.Name), "required", "Required JSON property is missing."));
            }
        }
    }
}

public enum MutationSchemaKind { Never, Any, String, Number, Boolean, Null, Array, Map, Object, Union, TaggedUnion, Reference, StringLiteral, NumberLiteral }
public sealed record MutationSchemaProperty(string Name, MutationSchemaNode Type, bool Optional = false);
public sealed class MutationSchemaNode
{
    public MutationSchemaKind Kind { get; }
    public string? Text { get; }
    public IReadOnlyList<MutationSchemaNode> Children { get; }
    public IReadOnlyDictionary<string, MutationSchemaProperty> Properties { get; }
    internal readonly record struct IndexedProperty(int Index, MutationSchemaProperty Property);
    internal IReadOnlyDictionary<string, IndexedProperty> IndexedProperties { get; }
    internal IReadOnlyList<IndexedProperty> RequiredProperties { get; }
    internal IReadOnlyDictionary<string, MutationSchemaNode> TaggedVariants { get; }
    internal MutationSchemaNode? UntaggedVariant { get; }
    public MutationSchemaNode(MutationSchemaKind kind, string? text = null, MutationSchemaNode[]? children = null, MutationSchemaProperty[]? properties = null)
    {
        Kind = kind;
        Text = text;
        Children = Array.AsReadOnly(children?.ToArray() ?? []);
        var propertyArray = properties?.ToArray() ?? [];
        Properties = new ReadOnlyDictionary<string, MutationSchemaProperty>(propertyArray.ToDictionary(p => p.Name, StringComparer.Ordinal));
        var indexed = propertyArray.Select((property, index) => new IndexedProperty(index, property)).ToArray();
        IndexedProperties = indexed.ToFrozenDictionary(property => property.Property.Name, StringComparer.Ordinal);
        RequiredProperties = Array.AsReadOnly(indexed.Where(property => !property.Property.Optional).ToArray());
        var variants = new Dictionary<string, MutationSchemaNode>(StringComparer.Ordinal);
        if (kind == MutationSchemaKind.TaggedUnion)
        {
            foreach (var child in Children)
            {
                if (child.Properties.TryGetValue(text!, out var tag) && tag.Type.Kind is MutationSchemaKind.StringLiteral or MutationSchemaKind.NumberLiteral)
                    variants.Add((tag.Type.Kind == MutationSchemaKind.StringLiteral ? "s:" : "n:") + tag.Type.Text, child);
                else
                {
                    if (UntaggedVariant != null) throw new ArgumentException("A tagged schema has multiple untagged variants.", nameof(children));
                    UntaggedVariant = child;
                }
            }
        }
        TaggedVariants = variants.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
