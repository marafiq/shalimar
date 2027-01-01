using System.Globalization;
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
        var errors = new List<MutationValidationError>(result.Errors.Count);
        foreach (var error in result.Errors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            errors.Add(new MutationValidationError(
                ValidationJsonPointer.For(typeof(T), error.PropertyName), error.ErrorCode, error.ErrorMessage));
        }
        return errors;
    }
}

internal static class ValidationJsonPointer
{
    internal static string For(Type rootType, string propertyPath)
    {
        if (propertyPath.Length == 0) return "";
        var parts = new List<string>();
        var type = rootType;
        var position = 0;
        while (position < propertyPath.Length)
        {
            if (propertyPath[position] != '[')
            {
                var start = position;
                while (position < propertyPath.Length && propertyPath[position] is not '.' and not '[') position++;
                var memberName = propertyPath[start..position];
                type = Nullable.GetUnderlyingType(type) ?? type;
                var contract = ShalimarMutationProtocol.InputJsonOptions.GetTypeInfo(type);
                var members = contract.Properties.Where(property =>
                    property.AttributeProvider is MemberInfo member && member.Name == memberName &&
                    (property.Get != null || property.Set != null)).ToArray();
                if (memberName.Length == 0 || contract.Kind != JsonTypeInfoKind.Object || members.Length != 1)
                    throw Invalid(propertyPath, $"'{memberName}' is not an unambiguous serialized CLR member of '{type}'");
                parts.Add(Escape(members[0].Name));
                type = members[0].PropertyType;
            }
            while (position < propertyPath.Length && propertyPath[position] == '[')
            {
                var end = propertyPath.IndexOf(']', position + 1);
                if (end < 0 || !int.TryParse(propertyPath.AsSpan(position + 1, end - position - 1),
                    NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                    throw Invalid(propertyPath, "collection indexes must be nonnegative integers");
                type = Nullable.GetUnderlyingType(type) ?? type;
                var contract = ShalimarMutationProtocol.InputJsonOptions.GetTypeInfo(type);
                if (contract.Kind != JsonTypeInfoKind.Enumerable)
                    throw Invalid(propertyPath, "indexed paths require a JSON array; dictionary enumeration indexes cannot identify JSON keys");
                if (type.IsArray && type.GetArrayRank() == 1) type = type.GetElementType()!;
                else
                {
                    var elements = type.GetInterfaces().Append(type)
                        .Where(item => item.IsGenericType && item.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                        .Select(item => item.GetGenericArguments()[0]).Distinct().ToArray();
                    if (elements.Length != 1) throw Invalid(propertyPath, "collection element type is ambiguous");
                    type = elements[0];
                }
                parts.Add(index.ToString(CultureInfo.InvariantCulture));
                position = end + 1;
            }
            if (position == propertyPath.Length) break;
            if (propertyPath[position] != '.' || ++position == propertyPath.Length)
                throw Invalid(propertyPath, "expected a CLR member after the collection or dot separator");
        }
        return "/" + string.Join('/', parts);
    }

    private static string Escape(string name) => name.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
    private static InvalidOperationException Invalid(string path, string reason) =>
        new($"FluentValidation path '{path}' cannot be mapped to the Shalimar JSON contract: {reason}. Use CLR member expressions and WithName for display labels.");
}
