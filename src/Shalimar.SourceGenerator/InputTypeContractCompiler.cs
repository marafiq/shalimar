using System.Globalization;
using Microsoft.CodeAnalysis;

namespace Shalimar.SourceGenerator;

// Deserialization is a direction, not the inverse of the output property list.
internal sealed partial class TypeContractCompiler
{
    private WireObject InputObjectBody(INamedTypeSymbol type, Location location)
    {
        if (type.IsAbstract || type.TypeKind == TypeKind.Interface)
            Fail(type, location, "input object types must be constructible, or declare tagged concrete subtypes");
        if (Attribute(type, "JsonObjectCreationHandlingAttribute") != null || Attribute(type, "JsonUnmappedMemberHandlingAttribute") != null)
            Fail(type, location, "input creation and unmapped-member handling are owned by the strict mutation profile");
        var constructors = type.InstanceConstructors.Where(c => !c.IsStatic).ToArray();
        var attributed = constructors.Where(c => Attribute(c, "JsonConstructorAttribute") != null).ToArray();
        IMethodSymbol? constructor = null;
        if (attributed.Length > 1) Fail(type, location, "only one JsonConstructor is permitted");
        else if (attributed.Length == 1) constructor = attributed[0];
        else if (!type.IsValueType)
        {
            var publicConstructors = constructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).ToArray();
            constructor = publicConstructors.FirstOrDefault(c => c.Parameters.Length == 0);
            if (constructor == null && publicConstructors.Length == 1) constructor = publicConstructors[0];
            if (constructor == null) Fail(type, location, "input DTO requires a public parameterless constructor, a single public constructor, or JsonConstructor");
        }
        var parameters = constructor?.Parameters.ToArray() ?? Array.Empty<IParameterSymbol>();
        var setsRequired = constructor?.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute") == true;
        var bound = new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default);
        var members = new List<WireProperty>();
        var clrMembers = new Dictionary<string, ISymbol>(StringComparer.Ordinal);
        var wireNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var current in Hierarchy(type))
        foreach (var member in current.GetMembers().OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (member.IsStatic || member.IsImplicitlyDeclared && member is IFieldSymbol) continue;
            ITypeSymbol memberType;
            bool writable;
            bool required;
            if (member is IPropertySymbol property)
            {
                if (property.IsIndexer) continue;
                var include = Attribute(member, "JsonIncludeAttribute") != null;
                if (!include && property.GetMethod?.DeclaredAccessibility != Accessibility.Public && property.SetMethod?.DeclaredAccessibility != Accessibility.Public) continue;
                memberType = property.Type;
                writable = property.SetMethod != null && (property.SetMethod.DeclaredAccessibility == Accessibility.Public || include);
                required = property.IsRequired && !setsRequired;
            }
            else if (member is IFieldSymbol field && Attribute(member, "JsonIncludeAttribute") != null)
            {
                memberType = field.Type;
                writable = !field.IsReadOnly;
                required = field.IsRequired && !setsRequired;
            }
            else continue;
            if (clrMembers.TryGetValue(member.Name, out var previous))
            {
                if (Attribute(previous, "JsonIgnoreAttribute") != null || Attribute(member, "JsonIgnoreAttribute") != null)
                {
                    Fail(memberType, location, "hidden input members with JsonIgnore require an unambiguous DTO projection");
                    continue;
                }
                if (WireName(previous) == WireName(member)) continue;
            }
            else clrMembers.Add(member.Name, member);
            var ignore = Attribute(member, "JsonIgnoreAttribute");
            var condition = ignore == null ? 0 : ignore.NamedArguments.FirstOrDefault(a => a.Key == "Condition").Value.Value is int value ? value : 1;
            if (condition is < 0 or > 5) Fail(memberType, location, "unsupported JsonIgnore condition");
            var parameter = parameters.FirstOrDefault(p => p.Name.Equals(member.Name, StringComparison.OrdinalIgnoreCase) && SymbolEqualityComparer.Default.Equals(p.Type, memberType));
            if (parameter != null && !bound.Add(parameter)) Fail(type, location, "a constructor parameter binds multiple input members");
            if (condition is 1 or 5)
            {
                if (parameter != null && !parameter.IsOptional) Fail(type, location, "required constructor parameters cannot bind ignored input members");
                continue;
            }
            if (condition == 3 && memberType.IsValueType && !(memberType is INamedTypeSymbol nullable && nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T))
                Fail(memberType, location, "WhenWritingNull cannot be applied to a non-nullable value type");
            required |= Attribute(member, "JsonRequiredAttribute") != null || parameter is { IsOptional: false };
            if (Attribute(member, "JsonExtensionDataAttribute") != null || Attribute(member, "JsonObjectCreationHandlingAttribute") != null)
                Fail(memberType, location, "extension data and populate semantics are not supported by strict mutation inputs");
            if (!writable && parameter == null)
            {
                if (required) Fail(type, location, "required input members need a setter, init accessor, or constructor binding");
                // A computed getter is an output member, not a writable input field.
                continue;
            }
            var nullabilityAttributes = member.GetAttributes().Concat(parameter == null ? Enumerable.Empty<AttributeData>() : parameter.GetAttributes());
            if (member is IPropertySymbol memberProperty && memberProperty.SetMethod is { } setter)
                nullabilityAttributes = nullabilityAttributes.Concat(setter.Parameters.SelectMany(p => p.GetAttributes()));
            if (nullabilityAttributes.Any(a => a.AttributeClass?.ToDisplayString() is
                "System.Diagnostics.CodeAnalysis.AllowNullAttribute" or "System.Diagnostics.CodeAnalysis.DisallowNullAttribute" or
                "System.Diagnostics.CodeAnalysis.MaybeNullAttribute" or "System.Diagnostics.CodeAnalysis.NotNullAttribute"))
                Fail(memberType, location, "nullability override attributes need an explicit input DTO projection");
            if (Attribute(member, "JsonPropertyNameAttribute") is AttributeData propertyName && propertyName.ConstructorArguments[0].Value == null)
                Fail(memberType, location, "JsonPropertyName must not be null");
            var wireName = WireName(member);
            if (!wireNames.Add(wireName)) Fail(type, location, "multiple input members bind JSON property '" + wireName + "'");
            var inputType = parameter?.Type ?? memberType;
            var actualType = inputType is INamedTypeSymbol n && n.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? n.TypeArguments[0] : inputType;
            var converter = Attribute(member, "JsonConverterAttribute");
            WireType wire;
            if (converter == null) wire = Resolve(inputType, member.Locations.FirstOrDefault() ?? location);
            else if ((IsStringEnumConverter(converter, actualType) || IsStrictEnumConverter(converter, actualType)) && actualType is INamedTypeSymbol enumeration)
            {
                wire = EnumConverterValues(enumeration, converter, location);
                if (!SymbolEqualityComparer.Default.Equals(actualType, inputType)) wire = wire.Nullable();
            }
            else wire = Fail(inputType, location, "custom input property converters require an explicit contract");
            var handling = Attribute(member, "JsonNumberHandlingAttribute");
            if (handling != null)
            {
                var flags = Convert.ToInt32(handling.ConstructorArguments[0].Value, CultureInfo.InvariantCulture);
                if ((flags & ~7) != 0 || !ReferenceEquals(wire.WithoutNull(), WireType.Number))
                    Fail(inputType, location, "input number handling is supported only for valid numeric scalar flags");
                else
                {
                    WireType number = WireType.Number;
                    if ((flags & 1) != 0) number = WireType.Union(number, WireType.String);
                    else if ((flags & 4) != 0) number = WireType.Union(number, new WireLiteral("NaN"), new WireLiteral("Infinity"), new WireLiteral("-Infinity"));
                    wire = wire.IsNullable ? number.Nullable() : number;
                }
            }
            members.Add(new WireProperty(wireName, wire, optional: !required));
        }
        foreach (var parameter in parameters)
            if (!bound.Contains(parameter)) Fail(type, location, "constructor parameter '" + parameter.Name + "' must bind a CLR property or included field with the same name and type (JsonPropertyName does not rename constructor parameters)");
        return new WireObject(members);
    }

    private static readonly HashSet<string> InputDictionaries = new(StringComparer.Ordinal) { "System.Collections.Generic.IDictionary<TKey, TValue>", "System.Collections.Generic.IReadOnlyDictionary<TKey, TValue>", "System.Collections.Generic.Dictionary<TKey, TValue>", "System.Collections.Generic.SortedDictionary<TKey, TValue>", "System.Collections.Generic.SortedList<TKey, TValue>", "System.Collections.Concurrent.ConcurrentDictionary<TKey, TValue>", "System.Collections.Immutable.ImmutableDictionary<TKey, TValue>", "System.Collections.Immutable.IImmutableDictionary<TKey, TValue>", "System.Collections.Immutable.ImmutableSortedDictionary<TKey, TValue>" };
    private static readonly HashSet<string> InputCollections = new(StringComparer.Ordinal) { "System.Collections.Generic.IEnumerable<T>", "System.Collections.Generic.ICollection<T>", "System.Collections.Generic.IList<T>", "System.Collections.Generic.IReadOnlyCollection<T>", "System.Collections.Generic.IReadOnlyList<T>", "System.Collections.Generic.ISet<T>", "System.Collections.Generic.HashSet<T>", "System.Collections.Generic.List<T>", "System.Collections.Generic.Queue<T>", "System.Collections.Generic.Stack<T>", "System.Collections.Generic.LinkedList<T>", "System.Collections.Generic.SortedSet<T>", "System.Collections.ObjectModel.Collection<T>", "System.Collections.ObjectModel.ObservableCollection<T>", "System.Collections.Concurrent.ConcurrentQueue<T>", "System.Collections.Concurrent.ConcurrentStack<T>", "System.Collections.Immutable.ImmutableArray<T>", "System.Collections.Immutable.ImmutableList<T>", "System.Collections.Immutable.IImmutableList<T>", "System.Collections.Immutable.ImmutableHashSet<T>", "System.Collections.Immutable.IImmutableSet<T>", "System.Collections.Immutable.ImmutableSortedSet<T>", "System.Collections.Immutable.ImmutableQueue<T>", "System.Collections.Immutable.IImmutableQueue<T>", "System.Collections.Immutable.ImmutableStack<T>", "System.Collections.Immutable.IImmutableStack<T>" };

    private bool InputCollectionSupported(INamedTypeSymbol type, bool dictionary)
    {
        // These STJ built-ins have verified factories. A DTO implementing IEnumerable
        // alone does not imply that the serializer can construct or populate it.
        var supported = dictionary ? InputDictionaries : InputCollections;
        if (supported.Contains(type.OriginalDefinition.ToDisplayString())) return true;
        if (type.IsAbstract || type.TypeKind == TypeKind.Interface || !type.InstanceConstructors.Any(c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0)) return false;
        return Hierarchy(type).Skip(1).Any(b => supported.Contains(b.OriginalDefinition.ToDisplayString()) && b.TypeKind == TypeKind.Class);
    }

    private bool LiteralFits(WireLiteral literal, WireType type)
    {
        if (type is WireReference reference && _declarations.TryGetValue(reference.Name, out var declaration)) return LiteralFits(literal, declaration.Type);
        if (type is WireUnion union) return union.Values.Any(v => LiteralFits(literal, v));
        if (type is WireLiteral other) return Equals(literal.Value, other.Value);
        return literal.Value is string ? ReferenceEquals(type, WireType.String) : ReferenceEquals(type, WireType.Number);
    }
}
