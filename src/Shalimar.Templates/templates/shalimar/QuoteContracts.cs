using Shalimar;

namespace ShalimarApp;

// Calculates a quote without placing or persisting an order.
public sealed record QuoteRequest(QuoteCustomer Customer, IReadOnlyList<QuoteLine> Lines, Dictionary<string, string?> Notes);
public sealed record QuoteCustomer(string Name, string? Email);
public sealed record QuoteLine(string Product, int Quantity);
public sealed record QuoteResponse(string CustomerName, int ItemCount, decimal Total);
public sealed record QuoteRejection(string Code, string Message);

public sealed class QuoteValidator : IMutationValidator<QuoteRequest>
{
    public ValueTask<IReadOnlyList<MutationValidationError>> ValidateAsync(QuoteRequest request, HttpContext http, CancellationToken cancellationToken)
    {
        var errors = new List<MutationValidationError>();
        if (string.IsNullOrWhiteSpace(request.Customer.Name)) errors.Add(new("/customer/name", "required", "Enter a customer name."));
        if (request.Lines.Count is < 1 or > 100) errors.Add(new("/lines", "count", "Supply between 1 and 100 lines."));
        for (var index = 0; index < request.Lines.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (request.Lines[index].Quantity is < 1 or > 100) errors.Add(new($"/lines/{index}/quantity", "range", "Quantity must be between 1 and 100."));
        }
        return ValueTask.FromResult<IReadOnlyList<MutationValidationError>>(errors);
    }
}
