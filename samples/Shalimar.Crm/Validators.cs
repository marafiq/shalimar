using System.Globalization;
using System.Net.Mail;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Shalimar;

namespace Shalimar.Crm;

/// <summary>Adapts FluentValidation results to the Shalimar mutation protocol.</summary>
public abstract class CrmValidator<T> : AbstractValidator<T>, IMutationValidator<T>
{
    protected CrmValidator() => RuleLevelCascadeMode = CascadeMode.Stop;
    public async ValueTask<IReadOnlyList<MutationValidationError>> ValidateAsync(T request, HttpContext http, CancellationToken cancellationToken)
    {
        var result = await ValidateAsync(request, cancellationToken);
        return result.Errors.Select(error => new MutationValidationError(JsonPointer.For<T>(error.PropertyName), error.ErrorCode, error.ErrorMessage)).ToArray();
    }
}

public sealed class ContactValidator : CrmValidator<Contact>
{
    public ContactValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254).EmailAddress().Must(value => MailAddress.TryCreate(value.Trim(), out var address) &&
            string.Equals(value.Trim(), address.Address, StringComparison.OrdinalIgnoreCase) && address.Host.Contains('.')).WithMessage("Enter a valid email address without a display name.");
        RuleFor(x => x.Phone).NotNull().MaximumLength(40).Must(value => value.All(ch => char.IsDigit(ch) || " +()-.".Contains(ch))).WithMessage("Use digits and standard phone punctuation.");
        RuleFor(x => x.Role).MaximumLength(120);
        RuleFor(x => x.CompanyId).Must(value => value != Guid.Empty).WithMessage("Use a record ID or leave the relationship empty.");
        RuleFor(x => x.OwnerId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.LastContact).NotEqual(default(DateOnly));
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.Tags).NotNull().Must(value => value.Length <= 12).WithMessage("Use at most 12 tags.");
        RuleForEach(x => x.Tags).NotEmpty().MaximumLength(40);
    }
}
public sealed class CompanyValidator : CrmValidator<Company>
{
    public CompanyValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Industry).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Location).NotEmpty().MaximumLength(160);
        RuleFor(x => x.OwnerId).NotEmpty();
        RuleFor(x => x.Website).NotNull().Must(value => value.IsAbsoluteUri && value.Scheme is "http" or "https" && value.Host.Length > 0 && value.UserInfo.Length == 0 && value.AbsoluteUri.Length <= 500)
            .WithMessage("Enter an HTTP or HTTPS website of at most 500 characters without embedded credentials.");
        RuleFor(x => x.Employees).InclusiveBetween(0, 10000000);
        RuleFor(x => x.AnnualRevenue).InclusiveBetween(0, 1000000000000m).PrecisionScale(15, 2, true);
    }
}
public sealed class DealValidator : CrmValidator<Deal>
{
    public DealValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CompanyId).Must(value => value != Guid.Empty).WithMessage("Use a record ID or leave the relationship empty.");
        RuleFor(x => x.ContactId).Must(value => value != Guid.Empty).WithMessage("Use a record ID or leave the relationship empty.");
        RuleFor(x => x.OwnerId).NotEmpty();
        RuleFor(x => x.Stage).IsInEnum();
        RuleFor(x => x.CloseDate).NotEqual(default(DateOnly));
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.Value).InclusiveBetween(0, 1000000000000m).PrecisionScale(15, 2, true);
        RuleFor(x => x.Probability).InclusiveBetween(0, 100);
    }
}
public sealed class TaskValidator : CrmValidator<CrmTask>
{
    public TaskValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(180);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.DueDate).NotEqual(default(DateOnly));
        RuleFor(x => x.ContactId).Must(value => value != Guid.Empty).WithMessage("Use a record ID or leave the relationship empty.");
        RuleFor(x => x.OwnerId).NotEmpty();
    }
}

/// <summary>Maps library-produced CLR property/index paths to JSON names, including escaped names.</summary>
internal static class JsonPointer
{
    internal static string For<T>(string propertyPath)
    {
        if (propertyPath.Length == 0) return "";
        var type = typeof(T);
        var parts = new List<string>();
        foreach (var segment in propertyPath.Split('.'))
        {
            var bracket = segment.IndexOf('[');
            var name = bracket < 0 ? segment : segment[..bracket];
            var property = type.GetProperty(name) ?? throw new InvalidOperationException($"Validation property '{name}' is absent from '{type}'.");
            var jsonName = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            parts.Add(jsonName.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal));
            type = property.PropertyType;
            while (bracket >= 0)
            {
                var end = segment.IndexOf(']', bracket);
                if (end < 0 || !int.TryParse(segment.AsSpan(bracket + 1, end - bracket - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                    throw new InvalidOperationException("Validation contains an unsupported collection index.");
                parts.Add(index.ToString(CultureInfo.InvariantCulture));
                type = type.IsArray ? type.GetElementType()! : type.GetInterfaces().Append(type).First(item => item.IsGenericType && item.GetGenericTypeDefinition() == typeof(IEnumerable<>)).GetGenericArguments()[0];
                bracket = segment.IndexOf('[', end + 1);
            }
        }
        return "/" + string.Join('/', parts);
    }
}

public static class CrmNormalization
{
    private static Guid Id(Guid value) => value == Guid.Empty ? Guid.NewGuid() : value;
    public static Contact Normalize(Contact value) => value with
    {
        Id = Id(value.Id), Name = value.Name.Trim(), Email = value.Email.Trim().ToLowerInvariant(), Phone = value.Phone.Trim(), Role = value.Role.Trim(), Notes = value.Notes.Trim(),
        Tags = value.Tags.Select(tag => tag.Trim()).Where(tag => tag.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    };
    public static Company Normalize(Company value) => value with
    {
        Id = Id(value.Id), Name = value.Name.Trim(), Industry = value.Industry.Trim(), Location = value.Location.Trim()
    };
    public static Deal Normalize(Deal value) => value with { Id = Id(value.Id), Name = value.Name.Trim(), Notes = value.Notes.Trim() };
    public static CrmTask Normalize(CrmTask value) => value with { Id = Id(value.Id), Title = value.Title.Trim() };
}
