using Shalimar;
using FluentValidation;

namespace Shalimar.Crm;

public sealed class TaskValidator : ShalimarValidator<CrmTask>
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
