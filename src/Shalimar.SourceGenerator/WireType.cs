namespace Shalimar.SourceGenerator;

/// <summary>JSON wire semantics, independent of TypeScript spelling.</summary>
internal abstract class WireType
{
    public static readonly WireType String = new WireAtom("string");
    public static readonly WireType Number = new WireAtom("number");
    public static readonly WireType Boolean = new WireAtom("boolean");
    public static readonly WireType Null = new WireAtom("null");
    public static readonly WireType Never = new WireAtom("never");
    public static WireType Union(params WireType[] values) => new WireUnion(values);
    public WireType Nullable() => Union(this, Null);
    public bool IsNullable => this is WireUnion union && union.Values.Any(t => ReferenceEquals(t, Null));
    public WireType WithoutNull() => this is WireUnion union
        ? Collapse(union.Values.Where(t => !ReferenceEquals(t, Null)).ToArray()) : this;
    private static WireType Collapse(WireType[] values) => values.Length == 1 ? values[0] : new WireUnion(values);
    public WireType WithNumberHandling(int flags)
    {
        var wasNullable = IsNullable;
        WireType result = (flags & 2) != 0 ? String : Number;
        if ((flags & 4) != 0 && (flags & 2) == 0)
            result = Union(result, new WireLiteral("NaN"), new WireLiteral("Infinity"), new WireLiteral("-Infinity"));
        return wasNullable ? result.Nullable() : result;
    }
}
internal sealed class WireAtom(string spelling) : WireType { public string Spelling { get; } = spelling; }
internal sealed class WireReference(string name) : WireType { public string Name { get; } = name; }
internal sealed class WireLiteral(object value) : WireType { public object Value { get; } = value; }
internal sealed class WireArray(WireType element) : WireType { public WireType Element { get; } = element; }
internal sealed class WireMap(WireType value) : WireType { public WireType Value { get; } = value; }
internal class WireUnion(WireType[] values) : WireType { public IReadOnlyList<WireType> Values { get; } = values; }
internal sealed class WireTaggedUnion(WireType[] values, string discriminator) : WireUnion(values)
{ public string Discriminator { get; } = discriminator; }
internal sealed class WireIntersection(WireType left, WireType right) : WireType
{ public WireType Left { get; } = left; public WireType Right { get; } = right; }
internal sealed class WireProperty(string name, WireType type, bool optional = false)
{ public string Name { get; } = name; public WireType Type { get; } = type; public bool Optional { get; } = optional; }
internal sealed class WireObject(IEnumerable<WireProperty> properties, WireType? indexValue = null) : WireType
{ public IReadOnlyList<WireProperty> Properties { get; } = properties.ToArray(); public WireType? IndexValue { get; } = indexValue; }
internal sealed class WireDeclaration(string name, WireType type, bool isInterface = false)
{ public string Name { get; } = name; public WireType Type { get; } = type; public bool IsInterface { get; } = isInterface; }
