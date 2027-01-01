using Microsoft.CodeAnalysis;
namespace Shalimar.SourceGenerator;

internal sealed partial class TypeContractCompiler
{
    // Unlike STJ's permissive string-enum converter, this verified runtime
    // converter has a finite contract in both directions. Reject name lookalikes.
    private static bool IsStrictEnumConverter(AttributeData attribute, ITypeSymbol type) =>
        attribute.AttributeClass?.ToDisplayString() == JsonNamespace + "JsonConverterAttribute" &&
        type.TypeKind == TypeKind.Enum &&
        attribute.ConstructorArguments.FirstOrDefault().Value is INamedTypeSymbol converter &&
        converter.ContainingAssembly.Name == "Shalimar.Runtime" &&
        converter.ContainingNamespace.ToDisplayString() == "Shalimar" &&
        converter.ContainingType == null && converter.MetadataName == "ShalimarEnumConverter`1" &&
        !converter.IsUnboundGenericType && converter.TypeArguments.Length == 1 &&
        SymbolEqualityComparer.Default.Equals(converter.TypeArguments[0], type);

    private WireType EnumConverterValues(INamedTypeSymbol type, AttributeData converter, Location location) =>
        IsStrictEnumConverter(converter, type) ? StrictEnumValues(type, location) : StringEnumValues(type, location);

    private WireType StrictEnumValues(INamedTypeSymbol type, Location location)
    {
        if (type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute"))
            return Fail(type, location, "ShalimarEnumConverter requires a non-flags enum with unique declared values and canonical CLR names");
        var fields = type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToArray();
        if (fields.Length == 0) return Fail(type, location, "ShalimarEnumConverter requires at least one declared enum value");
        var values = new HashSet<object>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (Attribute(field, "JsonStringEnumMemberNameAttribute") != null)
                return Fail(type, field.Locations.FirstOrDefault() ?? location, "ShalimarEnumConverter uses canonical CLR field names; JsonStringEnumMemberName is not supported");
            if (field.ConstantValue == null || !values.Add(field.ConstantValue))
                return Fail(type, field.Locations.FirstOrDefault() ?? location, "ShalimarEnumConverter does not support enum aliases or duplicate numeric values");
            if (string.IsNullOrEmpty(field.Name) || !names.Add(field.Name))
                return Fail(type, field.Locations.FirstOrDefault() ?? location, "ShalimarEnumConverter requires unique nonempty canonical CLR names");
        }
        return WireType.Union(names.OrderBy(name => name, StringComparer.Ordinal).Select(name => (WireType)new WireLiteral(name)).ToArray());
    }
}
