using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Shalimar.FluentValidation.Tests;

public sealed class AdapterTests
{
    private static readonly DefaultHttpContext Http = new();

    [Fact]
    public async Task ActualRulesMapNestedRenamedAndIndexedWireMembers()
    {
        var validator = new OrderValidator();
        var errors = await validator.ValidateAsync(new Order(new Customer(""), [new Line(0)], [""]), Http, default);
        Assert.Collection(errors,
            error => Assert.Equal(new MutationValidationError("/buyer~1info~0/display.name", "required", "Enter a name."), error),
            error => Assert.Equal(new MutationValidationError("/lineItems/0/quantity", "range", "Enter a positive quantity."), error),
            error => Assert.Equal("/labels/0", error.Path));
    }

    [Fact]
    public async Task DisplayLabelsDoNotOverrideWirePathsAndFieldsAccumulate()
    {
        var errors = await new NamedValidator().ValidateAsync(new Customer(""), Http, default);
        var error = Assert.Single(errors);
        Assert.Equal("/display.name", error.Path);
        Assert.Equal("NotEmptyValidator", error.Code);
        Assert.Contains("Customer display name", error.Message);
    }

    [Fact]
    public async Task RootValidationRemainsRootAndPreservesCustomCodeAndMessage()
    {
        var errors = await new RootValidator().ValidateAsync(new Customer("value"), Http, default);
        Assert.Equal(new MutationValidationError("", "conflict", "This combination is unavailable."), Assert.Single(errors));
    }

    [Fact]
    public async Task InheritedMembersAndIncludeFieldsUseSerializerMetadata()
    {
        var errors = await new DerivedValidator().ValidateAsync(new Derived(), Http, default);
        Assert.Equal(new[] { "/inherited", "/field~1value" }, errors.Select(error => error.Path));
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("lineItems[0].Quantity")]
    [InlineData("Lines[-1].Quantity")]
    [InlineData("Lines[0]broken")]
    [InlineData("Lines[0].")]
    public async Task UnresolvableCustomPathsFailInsteadOfInventingAField(string path)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new CustomPathValidator(path).ValidateAsync(new Order(new Customer("valid"), [], []), Http, default));
        Assert.Contains("cannot be mapped", exception.Message);
    }

    [Fact]
    public async Task DictionaryEnumerationIndexIsNotMisreportedAsAJsonKey()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new DictionaryValidator().ValidateAsync(new Dictionary<string, string> { ["real/key"] = "" }, Http, default));
    }

    [Fact]
    public async Task CancellationIsForwardedToAsyncRules()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        var validator = new AsyncValidator(entered);
        var validation = validator.ValidateAsync(new Customer("value"), Http, cancellation.Token).AsTask();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => validation);
    }

    [Fact]
    public async Task AlreadyCancelledRequestDoesNotRunRules()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await new NamedValidator().ValidateAsync(new Customer(""), Http, cancellation.Token));
    }

    private sealed record Customer([property: JsonPropertyName("display.name")] string Name);
    private sealed record Line(int Quantity);
    private sealed record Order(
        [property: JsonPropertyName("buyer/info~")] Customer Customer,
        [property: JsonPropertyName("lineItems")] IReadOnlyList<Line> Lines,
        string[] Labels);
    private sealed class OrderValidator : ShalimarValidator<Order>
    {
        public OrderValidator()
        {
            RuleFor(order => order.Customer.Name).NotEmpty().WithErrorCode("required").WithMessage("Enter a name.");
            RuleForEach(order => order.Lines).ChildRules(line => line.RuleFor(value => value.Quantity)
                .GreaterThan(0).WithErrorCode("range").WithMessage("Enter a positive quantity."));
            RuleForEach(order => order.Labels).NotEmpty();
        }
    }
    private sealed class NamedValidator : ShalimarValidator<Customer>
    {
        public NamedValidator() => RuleFor(customer => customer.Name).NotEmpty().WithName("Customer display name");
    }
    private sealed class RootValidator : ShalimarValidator<Customer>
    {
        public RootValidator() => RuleFor(customer => customer).Must(_ => false).WithErrorCode("conflict").WithMessage("This combination is unavailable.");
    }
    private class Base { public string Inherited { get; set; } = ""; }
    private sealed class Derived : Base { [JsonInclude, JsonPropertyName("field/value")] public string Field = ""; }
    private sealed class DerivedValidator : ShalimarValidator<Derived>
    {
        public DerivedValidator() { RuleFor(value => value.Inherited).NotEmpty(); RuleFor(value => value.Field).NotEmpty(); }
    }
    private sealed class CustomPathValidator : ShalimarValidator<Order>
    {
        public CustomPathValidator(string path) => RuleFor(order => order).Custom((_, context) => context.AddFailure(path, "Invalid."));
    }
    private sealed class DictionaryValidator : ShalimarValidator<Dictionary<string, string>>
    {
        public DictionaryValidator() => RuleForEach(value => value).Must(pair => pair.Value.Length > 0);
    }
    private sealed class AsyncValidator : ShalimarValidator<Customer>
    {
        public AsyncValidator(TaskCompletionSource entered) => RuleFor(customer => customer.Name).MustAsync(async (_, token) =>
        {
            entered.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return true;
        });
    }
}
