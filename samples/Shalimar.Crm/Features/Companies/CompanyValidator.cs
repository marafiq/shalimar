using Shalimar;
using FluentValidation;

namespace Shalimar.Crm;

public sealed class CompanyValidator : ShalimarValidator<Company>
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
