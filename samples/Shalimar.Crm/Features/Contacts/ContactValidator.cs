using Shalimar;
using FluentValidation;
using System.Net.Mail;

namespace Shalimar.Crm;

public sealed class ContactValidator : ShalimarValidator<Contact>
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
