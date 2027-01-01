using FluentValidation;
using Shalimar;

namespace ShalimarApp;

// Calculates a quote without placing or persisting an order.
public sealed record QuoteRequest(QuoteCustomer Customer, IReadOnlyList<QuoteLine> Lines, Dictionary<string, string?> Notes);
public sealed record QuoteCustomer(string Name, string? Email);
public sealed record QuoteLine(string Product, int Quantity);
public sealed record QuoteResponse(string CustomerName, int ItemCount, decimal Total);
public sealed record QuoteRejection(string Code, string Message);

public sealed class QuoteValidator : ShalimarValidator<QuoteRequest>
{
    public QuoteValidator()
    {
        RuleFor(request => request.Customer.Name).NotEmpty()
            .WithErrorCode("required").WithMessage("Enter a customer name.");
        RuleFor(request => request.Lines).Must(lines => lines.Count is >= 1 and <= 100)
            .WithErrorCode("count").WithMessage("Supply between 1 and 100 lines.");
        RuleForEach(request => request.Lines).ChildRules(line =>
            line.RuleFor(item => item.Quantity).InclusiveBetween(1, 100)
                .WithErrorCode("range").WithMessage("Quantity must be between 1 and 100."));
    }
}
