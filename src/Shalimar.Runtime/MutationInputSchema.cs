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
        Check(_root, value, "", errors, cancellationToken);
        return errors;
    }

    private static string Pointer(string path, string name) => path + "/" + name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private static void CheckDuplicates(JsonElement value, string path, List<MutationValidationError> errors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (errors.Count >= 64) return;
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            {
                if (errors.Count >= 64) break;
                var child = Pointer(path, property.Name);
                if (!names.Add(property.Name)) errors.Add(new(child, "duplicate", "Duplicate JSON property."));
                else CheckDuplicates(property.Value, child, errors, token);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                if (errors.Count >= 64) break;
                CheckDuplicates(item, Pointer(path, (index++).ToString(System.Globalization.CultureInfo.InvariantCulture)), errors, token);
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

    private void Check(MutationSchemaNode node, JsonElement value, string path, List<MutationValidationError> errors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (errors.Count >= 64) return;
        if (node.Kind == MutationSchemaKind.Reference)
        {
            if (!_definitions.TryGetValue(node.Text!, out var definition)) throw new InvalidOperationException("Generated mutation schema references an absent definition.");
            Check(definition, value, path, errors, token);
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
                else Check(selected, value, path, errors, token);
            }
            else if (node.UntaggedVariant != null) Check(node.UntaggedVariant, value, path, errors, token);
            else errors.Add(new(Pointer(path, node.Text!), "required", "A type discriminator is required."));
            return;
        }
        if (node.Kind == MutationSchemaKind.Union)
        {
            List<MutationValidationError>? best = null;
            var hasCompatibleKind = node.Children.Any(candidate => CompatibleKind(candidate, value.ValueKind));
            foreach (var variant in node.Children)
            {
                if (hasCompatibleKind && !CompatibleKind(variant, value.ValueKind)) continue;
                var candidate = new List<MutationValidationError>();
                Check(variant, value, path, candidate, token);
                if (candidate.Count == 0) return;
                if (best == null || candidate.Count < best.Count) best = candidate;
            }
            errors.AddRange((best ?? [new(path, "type", "Value does not match a supported input shape.")]).Take(64 - errors.Count));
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
            errors.Add(new(path, "type", "Value does not match the declared input type."));
            return;
        }
        if (node.Kind == MutationSchemaKind.Any)
        {
            CheckDuplicates(value, path, errors, token);
        }
        else if (node.Kind == MutationSchemaKind.Array)
        {
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                if (errors.Count >= 64) break;
                Check(node.Children[0], item, Pointer(path, (index++).ToString(System.Globalization.CultureInfo.InvariantCulture)), errors, token);
            }
        }
        else if (node.Kind is MutationSchemaKind.Object or MutationSchemaKind.Map)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            {
                if (errors.Count >= 64) break;
                var child = Pointer(path, property.Name);
                if (!seen.Add(property.Name))
                {
                    errors.Add(new(child, "duplicate", "Duplicate JSON property."));
                    continue;
                }
                if (node.Properties.TryGetValue(property.Name, out var declared)) Check(declared.Type, property.Value, child, errors, token);
                else if (node.Kind == MutationSchemaKind.Map) Check(node.Children[0], property.Value, child, errors, token);
                else errors.Add(new(child, "unknown", "Unknown JSON property."));
            }
            foreach (var property in node.Properties.Values)
            {
                if (errors.Count >= 64) break;
                if (!property.Optional && !seen.Contains(property.Name)) errors.Add(new(Pointer(path, property.Name), "required", "Required JSON property is missing."));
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
    internal IReadOnlyDictionary<string, MutationSchemaNode> TaggedVariants { get; }
    internal MutationSchemaNode? UntaggedVariant { get; }
    public MutationSchemaNode(MutationSchemaKind kind, string? text = null, MutationSchemaNode[]? children = null, MutationSchemaProperty[]? properties = null)
    {
        Kind = kind;
        Text = text;
        Children = Array.AsReadOnly(children?.ToArray() ?? []);
        Properties = new ReadOnlyDictionary<string, MutationSchemaProperty>((properties ?? []).ToDictionary(p => p.Name, StringComparer.Ordinal));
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
