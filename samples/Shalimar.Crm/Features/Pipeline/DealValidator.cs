using Shalimar;
using FluentValidation;

namespace Shalimar.Crm;

public sealed class DealValidator : ShalimarValidator<Deal>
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
