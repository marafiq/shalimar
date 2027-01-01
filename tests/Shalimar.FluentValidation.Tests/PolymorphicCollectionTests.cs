using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Shalimar.FluentValidation.Tests;

public sealed class PolymorphicCollectionTests
{
    [Fact]
    public async Task TaggedEnumerableUsesActualValuesEnvelope()
    {
        var request = new Request(new SpecialItems { "" });
        await AssertErrors(request, new RequestValidator(), "/items/$values/0");
    }

    [Fact]
    public async Task PlainBaseAndUntaggedSubtypeRemainJsonArrays()
    {
        await AssertErrors(new Request(new Items { "" }), new RequestValidator(), "/items/0");
        await AssertErrors(new Request(new UntaggedItems { "" }), new RequestValidator(), "/items/0");
    }

    [Fact]
    public async Task RootTaggedCollectionUsesValuesEnvelopeWithCustomDiscriminator()
    {
        Items request = new SpecialItems { "" };
        await AssertErrors(request, new ItemsValidator(), "/$values/0");
    }

    [Fact]
    public async Task NestedCollectionsFollowEachDeclaredElementContract()
    {
        var request = new Nested(new Groups { new SpecialItems { "" }, new Items { "" } });
        await AssertErrors(request, new NestedValidator(), "/groups/$values/0/$values/0", "/groups/$values/1/0");
    }

    [Fact]
    public async Task RenamedOverrideWithTwoSerializedMembersRejectsAmbiguousClrPath()
    {
        BaseEnvelope request = new SpecialEnvelope { Items = new SpecialItems { "" }, Value = "" };
        var metadata = ShalimarMutationProtocol.InputJsonOptions.GetTypeInfo(typeof(SpecialEnvelope));
        var wireNames = metadata.Properties.Where(property => property.AttributeProvider is MemberInfo member && member.Name == "Value")
            .Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "changed/value~", "value" }, wireNames);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(request, ShalimarMutationProtocol.InputJsonOptions));
        Assert.Equal("", json.RootElement.GetProperty("changed/value~").GetString());
        Assert.Equal("", json.RootElement.GetProperty("value").GetString());
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new EnvelopeValidator().ValidateAsync(request, new DefaultHttpContext(), default));
        Assert.Contains("unambiguous serialized CLR member", exception.Message);
    }

    [Fact]
    public async Task DerivedOnlyRenamedMemberAndInheritedCollectionFollowActualSubtype()
    {
        BaseMessage request = new SpecialMessage { Items = new SpecialItems { "" }, RenamedValue = "" };
        await AssertErrors(request, new MessageValidator(), "/changed~1value~0", "/items/$values/0");
    }

    [Fact]
    public async Task DeclaredConcreteSubtypeDoesNotInheritTheBaseDiscriminatorEnvelope()
    {
        var request = new ConcreteRequest(new SpecialItems { "" });
        await AssertErrors(request, new ConcreteValidator(), "/items/0");
    }

    [Fact]
    public async Task ExplicitRootPropertyOverrideIsNotTreatedAsAnInferredAlias()
    {
        Items request = new SpecialItems { "" };
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await new OverriddenRootValidator().ValidateAsync(request, new DefaultHttpContext(), default));
    }

    private sealed class OverriddenRootValidator : ShalimarValidator<Items>
    {
        public OverriddenRootValidator() => RuleForEach(entries => entries).NotEmpty().OverridePropertyName("invented");
    }

    private static async Task AssertErrors<T>(T request, ShalimarValidator<T> validator, params string[] expected)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(request, ShalimarMutationProtocol.InputJsonOptions));
        var errors = await validator.ValidateAsync(request, new DefaultHttpContext(), default);
        Assert.Equal(expected, errors.Select(error => error.Path));
        foreach (var error in errors)
        {
            var value = document.RootElement;
            foreach (var escaped in error.Path.Split('/').Skip(1))
            {
                var part = escaped.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
                value = value.ValueKind == JsonValueKind.Array ? value[int.Parse(part, System.Globalization.CultureInfo.InvariantCulture)] : value.GetProperty(part);
            }
            Assert.Equal("", value.GetString());
        }
    }

    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(SpecialItems), "items")]
    [JsonDerivedType(typeof(UntaggedItems))]
    public class Items : List<string> { }
    public sealed class SpecialItems : Items { }
    public sealed class UntaggedItems : Items { }
    public sealed record Request(Items Items);
    public sealed record ConcreteRequest(SpecialItems Items);
    [JsonDerivedType(typeof(Groups), "groups")]
    public abstract class GroupBase : List<Items> { }
    public sealed class Groups : GroupBase { }
    public sealed record Nested(GroupBase Groups);
    [JsonDerivedType(typeof(SpecialEnvelope), "special")]
    public abstract class BaseEnvelope { public Items Items { get; set; } = new(); public abstract string Value { get; set; } }
    public sealed class SpecialEnvelope : BaseEnvelope { [JsonPropertyName("changed/value~")] public override string Value { get; set; } = ""; }
    [JsonDerivedType(typeof(SpecialMessage), "special")]
    public abstract class BaseMessage { public Items Items { get; set; } = new(); }
    public sealed class SpecialMessage : BaseMessage { [JsonPropertyName("changed/value~")] public string RenamedValue { get; set; } = ""; }
    private sealed class MessageValidator : ShalimarValidator<BaseMessage>
    {
        public MessageValidator() => RuleFor(value => value).SetInheritanceValidator(derived => derived.Add<SpecialMessage>(new SpecialMessageValidator()));
    }
    private sealed class SpecialMessageValidator : ShalimarValidator<SpecialMessage>
    {
        public SpecialMessageValidator() { RuleFor(value => value.RenamedValue).NotEmpty(); RuleForEach(value => value.Items).NotEmpty(); }
    }
    private sealed class RequestValidator : ShalimarValidator<Request> { public RequestValidator() => RuleForEach(value => value.Items).NotEmpty(); }
    private sealed class ItemsValidator : ShalimarValidator<Items> { public ItemsValidator() => RuleForEach(entries => entries).NotEmpty(); }
    private sealed class ConcreteValidator : ShalimarValidator<ConcreteRequest> { public ConcreteValidator() => RuleForEach(value => value.Items).NotEmpty(); }
    private sealed class NestedValidator : ShalimarValidator<Nested> { public NestedValidator() => RuleForEach(value => value.Groups).Cascade(CascadeMode.Continue).SetValidator(new ItemsValidator()); }
    private sealed class EnvelopeValidator : ShalimarValidator<BaseEnvelope>
    {
        public EnvelopeValidator() { RuleFor(value => value.Value).NotEmpty(); RuleForEach(value => value.Items).NotEmpty(); }
    }
}
