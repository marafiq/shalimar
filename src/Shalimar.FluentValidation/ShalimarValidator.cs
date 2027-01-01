using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace Shalimar;

/// <summary>
/// Write FluentValidation rules against CLR members; Shalimar returns their field errors as
/// JSON Pointers using its fixed mutation serialization profile. Nested objects and indexed
/// collections are supported. Rule chains stop at their first failure; other fields still run.
/// </summary>
/// <remarks>
/// Use WithName to change a displayed label. OverridePropertyName must remain a resolvable CLR
/// member path. Arbitrary JSON paths and dictionary enumeration indexes are not inferred.
/// </remarks>
public abstract class ShalimarValidator<T> : AbstractValidator<T>, IMutationValidator<T>
{
    protected ShalimarValidator() => RuleLevelCascadeMode = CascadeMode.Stop;

    public async ValueTask<IReadOnlyList<MutationValidationError>> ValidateAsync(
        T request, HttpContext http, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        cancellationToken.ThrowIfCancellationRequested();
        var result = await ValidateAsync(request, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (result.Errors.Count == 0) return Array.Empty<MutationValidationError>();
        var errors = new List<MutationValidationError>(result.Errors.Count);
        using var paths = new ValidationJsonPointer(typeof(T), request, cancellationToken);
        // FluentValidation infers a parameter-name prefix only for a root RuleForEach
        // identity expression. Derive that alias from actual rule metadata, never from
        // an arbitrary error string or an overridden property name.
        var rules = CreateDescriptor().Rules.ToArray();
        var aliases = rules.Where(rule => string.IsNullOrEmpty(rule.PropertyName) &&
                rule.GetType().GetInterfaces().Any(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ICollectionRule<,>)))
            .Select(rule => RootParameter(rule.Expression)).Where(name => !string.IsNullOrEmpty(name))
            .Cast<string>().Where(name => !rules.Any(rule => rule.PropertyName == name)).Distinct(StringComparer.Ordinal).ToArray();
        foreach (var error in result.Errors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = error.PropertyName;
            foreach (var alias in aliases)
                if (path.StartsWith(alias + "[", StringComparison.Ordinal)) { path = path[alias.Length..]; break; }
            errors.Add(new MutationValidationError(paths.For(path), error.ErrorCode, error.ErrorMessage));
        }
        return errors;
    }

    private static string? RootParameter(LambdaExpression? expression)
    {
        if (expression == null || expression.Parameters.Count != 1) return null;
        Expression body = expression.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion) body = conversion.Operand;
        return ReferenceEquals(body, expression.Parameters[0]) ? expression.Parameters[0].Name : null;
    }
}

internal sealed class ValidationJsonPointer(Type rootType, object? root, CancellationToken cancellationToken) : IDisposable
{
    private readonly Dictionary<object, Dictionary<JsonPropertyInfo, object?>> memberValues = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, IndexedValues> indexedValues = new(ReferenceEqualityComparer.Instance);

    internal string For(string propertyPath)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (propertyPath.Length == 0) return "";
        var parts = new List<string>();
        var type = rootType;
        var value = root;
        var position = 0;
        while (position < propertyPath.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (propertyPath[position] != '[')
            {
                var start = position;
                while (position < propertyPath.Length && propertyPath[position] is not '.' and not '[') position++;
                var memberName = propertyPath[start..position];
                if (value == null) throw Invalid(propertyPath, "cannot traverse a null object");
                var (contract, _) = Contract(type, value, propertyPath);
                var members = contract.Properties.Where(property =>
                    property.AttributeProvider is MemberInfo member && member.Name == memberName &&
                    (property.Get != null || property.Set != null)).ToArray();
                if (memberName.Length == 0 || contract.Kind != JsonTypeInfoKind.Object || members.Length != 1)
                    throw Invalid(propertyPath, $"'{memberName}' is not an unambiguous serialized CLR member of '{contract.Type}'");
                parts.Add(Escape(members[0].Name));
                type = members[0].PropertyType;
                // Leaf errors need only the member name. Read values only to follow a deeper path.
                if (position < propertyPath.Length) value = Member(value, members[0], propertyPath);
            }
            while (position < propertyPath.Length && propertyPath[position] == '[')
            {
                var end = propertyPath.IndexOf(']', position + 1);
                if (end < 0 || !int.TryParse(propertyPath.AsSpan(position + 1, end - position - 1),
                    NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                    throw Invalid(propertyPath, "collection indexes must be nonnegative integers");
                var (contract, tagged) = Contract(type, value, propertyPath);
                if (contract.Kind != JsonTypeInfoKind.Enumerable)
                    throw Invalid(propertyPath, "indexed paths require a JSON array; dictionary enumeration indexes cannot identify JSON keys");
                // System.Text.Json wraps discriminator-bearing enumerables, but not plain
                // collections or registered derived collections without a discriminator.
                if (tagged) parts.Add("$values");
                type = ElementType(contract.Type, propertyPath);
                value = Element(value, index, propertyPath);
                parts.Add(index.ToString(CultureInfo.InvariantCulture));
                position = end + 1;
            }
            if (position == propertyPath.Length) break;
            if (propertyPath[position] != '.' || ++position == propertyPath.Length)
                throw Invalid(propertyPath, "expected a CLR member after the collection or dot separator");
        }
        return "/" + string.Join('/', parts);
    }

    private static (JsonTypeInfo Contract, bool Tagged) Contract(Type declaredType, object? value, string path)
    {
        declaredType = Nullable.GetUnderlyingType(declaredType) ?? declaredType;
        var options = ShalimarMutationProtocol.InputJsonOptions;
        var contract = options.GetTypeInfo(declaredType);
        if (value == null || contract.PolymorphismOptions is not { } polymorphism) return (contract, false);
        var runtimeType = value.GetType();
        foreach (var derived in polymorphism.DerivedTypes)
            if (derived.DerivedType == runtimeType)
                return (options.GetTypeInfo(runtimeType), derived.TypeDiscriminator != null);
        if (runtimeType == declaredType) return (contract, false);
        // The contract compiler rejects fallback polymorphism too. Do not fabricate an
        // ancestor's wire shape for an undeclared runtime subtype.
        throw Invalid(path, $"runtime subtype '{runtimeType}' is not registered in the declared JSON polymorphic contract '{declaredType}'");
    }

    private object? Member(object? value, JsonPropertyInfo member, string path)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (value == null || member.Get == null) throw Invalid(path, "cannot traverse a null or unreadable member");
        if (!memberValues.TryGetValue(value, out var members)) memberValues.Add(value, members = new());
        if (!members.TryGetValue(member, out var result))
        {
            result = member.Get(value);
            cancellationToken.ThrowIfCancellationRequested();
            members.Add(member, result);
        }
        return result;
    }

    private object? Element(object? value, int index, string path)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (value is System.Collections.IList list)
        {
            if (index >= list.Count) throw Invalid(path, "collection index is outside the submitted value");
            var element = list[index];
            cancellationToken.ThrowIfCancellationRequested();
            return element;
        }
        if (value is not System.Collections.IEnumerable sequence) throw Invalid(path, "cannot traverse a null or unreadable collection");
        if (!indexedValues.TryGetValue(value, out var items))
        {
            items = new IndexedValues(sequence.GetEnumerator());
            indexedValues.Add(value, items);
        }
        // Advance only as far as the requested index, once per collection instance.
        while (items.Values.Count <= index)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var moved = items.Enumerator.MoveNext();
            cancellationToken.ThrowIfCancellationRequested();
            if (!moved) throw Invalid(path, "collection index is outside the submitted value");
            items.Values.Add(items.Enumerator.Current);
            cancellationToken.ThrowIfCancellationRequested();
        }
        return items.Values[index];
    }

    private static Type ElementType(Type type, string path)
    {
        if (type.IsArray && type.GetArrayRank() == 1) return type.GetElementType()!;
        var elements = type.GetInterfaces().Append(type)
            .Where(item => item.IsGenericType && item.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            .Select(item => item.GetGenericArguments()[0]).Distinct().ToArray();
        return elements.Length == 1 ? elements[0] : throw Invalid(path, "collection element type is ambiguous");
    }

    public void Dispose()
    {
        foreach (var items in indexedValues.Values) (items.Enumerator as IDisposable)?.Dispose();
    }
    private sealed class IndexedValues(System.Collections.IEnumerator enumerator)
    {
        internal System.Collections.IEnumerator Enumerator { get; } = enumerator;
        internal List<object?> Values { get; } = [];
    }
    private static string Escape(string name) => name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
    private static InvalidOperationException Invalid(string path, string reason) =>
        new($"FluentValidation path '{path}' cannot be mapped to the Shalimar JSON contract: {reason}. Use CLR member expressions and WithName for display labels.");
}
