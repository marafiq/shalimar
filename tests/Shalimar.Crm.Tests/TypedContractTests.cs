using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Shalimar;
using Xunit;

namespace Shalimar.Crm.Tests;

public class TypedContractTests
{
    [Fact]
    public void OptionsDeriveFromEnumsAndCarryStageSemantics()
    {
        var options = CrmOptions.Create();
        Assert.Equal(Enum.GetValues<ContactStatus>(), options.ContactStatuses.Select(option => option.Value));
        Assert.Equal(Enum.GetValues<TaskKind>(), options.TaskKinds.Select(option => option.Value));
        Assert.Equal(Enum.GetValues<TaskPriority>(), options.TaskPriorities.Select(option => option.Value));
        Assert.Equal(Enum.GetValues<ActivityKind>(), options.ActivityKinds.Select(option => option.Value));
        Assert.Equal(Enum.GetValues<MemberColor>(), options.MemberColors.Select(option => option.Value));
        Assert.Equal("Follow-up", options.TaskKinds.Single(option => option.Value == TaskKind.FollowUp).Label);
        Assert.Equal(new[] { DealStage.Won, DealStage.Lost }, options.DealStages.Where(option => option.IsClosed).Select(option => option.Value));
        Assert.Equal(100, options.DealStages.Single(option => option.IsWon).DefaultProbability);
    }

    [Fact]
    public async Task RequiredOwnersAndNullableRelationshipsHaveDistinctValidation()
    {
        var contact = SeedData.CreateSnapshot().Contacts[0];
        IMutationValidator<Contact> validator = new ContactValidator();
        Assert.Empty(await validator.ValidateAsync(contact with { CompanyId = null }, new DefaultHttpContext(), default));
        Assert.Contains(await validator.ValidateAsync(contact with { CompanyId = Guid.Empty }, new DefaultHttpContext(), default), error => error.Path == "/companyId");
        Assert.Contains(await validator.ValidateAsync(contact with { OwnerId = Guid.Empty }, new DefaultHttpContext(), default), error => error.Path == "/ownerId");
    }

    [Theory]
    [InlineData("2026-02-30", "lastContact")]
    [InlineData("not-a-guid", "id")]
    [InlineData("customer", "status")]
    [InlineData("Unknown", "status")]
    public void InvalidDatesIdsAndEnumNamesFailFixedProfileDeserialization(string value, string property)
    {
        var options = ShalimarMutationProtocol.InputJsonOptions;
        var json = JsonNode.Parse(JsonSerializer.Serialize(SeedData.CreateSnapshot().Contacts[0], options))!;
        json[property] = value;
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Contact>(json.ToJsonString(), options));
    }

    [Fact]
    public void EnumInputRejectsIntegersAndTypedScalarsRoundTrip()
    {
        var options = ShalimarMutationProtocol.InputJsonOptions;
        var original = SeedData.CreateSnapshot().Contacts[0];
        var json = JsonNode.Parse(JsonSerializer.Serialize(original, options))!;
        Assert.Equal(original.Status.ToString(), json["status"]!.GetValue<string>());
        var roundTrip = JsonSerializer.Deserialize<Contact>(json.ToJsonString(), options)!;
        Assert.Equal(original.Id, roundTrip.Id); Assert.Equal(original.LastContact, roundTrip.LastContact); Assert.Equal(original.Status, roundTrip.Status);
        json["status"] = 2;
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Contact>(json.ToJsonString(), options));
    }

    [Fact]
    public async Task RealFluentValidationRulesMapJsonNamesAndCollectionIndexes()
    {
        var validator = new RenamedValidator();
        Assert.IsAssignableFrom<AbstractValidator<Renamed>>(validator);
        var errors = await validator.ValidateAsync(new("", [""]), new DefaultHttpContext(), default);
        Assert.Contains(errors, error => error.Path == "/display~1name~0");
        Assert.Contains(errors, error => error.Path == "/labels/0");
    }
    private sealed record Renamed([property: JsonPropertyName("display/name~")] string Title, string[] Labels);
    private sealed class RenamedValidator : ShalimarValidator<Renamed>
    {
        public RenamedValidator() { RuleFor(x => x.Title).NotEmpty(); RuleForEach(x => x.Labels).NotEmpty(); }
    }
}
