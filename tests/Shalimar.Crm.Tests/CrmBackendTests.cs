using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Shalimar;
using Shalimar.Crm;
using Xunit;

namespace Shalimar.Crm.Tests;

public class CrmBackendTests
{
    [Fact]
    public void SeedIsRichDeterministicAndAllRelationshipsResolve()
    {
        var data = SeedData.CreateSnapshot();
        Assert.True(data.Contacts.Length >= 20); Assert.True(data.Companies.Length >= 8);
        Assert.True(data.Deals.Length >= 18); Assert.True(data.Tasks.Length >= 12); Assert.True(data.Activities.Length >= 10);
        Assert.Equal(4, data.Members.Length); Assert.Equal(new DateOnly(2026, 6, 18), data.Today);
        Assert.Equal(JsonSerializer.Serialize(data), JsonSerializer.Serialize(SeedData.CreateSnapshot()));
        Assert.Equal(Enum.GetValues<DealStage>().Order(), data.Deals.Select(deal => deal.Stage).Distinct().Order());
        Assert.Equal(Enum.GetValues<ContactStatus>().Order(), data.Contacts.Select(contact => contact.Status).Distinct().Order());
        var companies = data.Companies.Select(item => item.Id).ToHashSet();
        var contacts = data.Contacts.Select(item => item.Id).ToHashSet();
        var members = data.Members.Select(item => item.Id).ToHashSet();
        Assert.Equal(data.Contacts.Length, contacts.Count); Assert.Equal(data.Companies.Length, companies.Count);
        Assert.All(data.Contacts, item => { Assert.Contains(item.CompanyId.GetValueOrDefault(), companies); Assert.Contains(item.OwnerId, members); });
        Assert.All(data.Deals, item => { Assert.Contains(item.CompanyId.GetValueOrDefault(), companies); Assert.Contains(item.ContactId.GetValueOrDefault(), contacts); Assert.Contains(item.OwnerId, members); Assert.Equal(item.CompanyId, data.Contacts.Single(contact => contact.Id == item.ContactId).CompanyId); });
        Assert.All(data.Tasks, item => { Assert.Contains(item.ContactId.GetValueOrDefault(), contacts); Assert.Contains(item.OwnerId, members); });
        Assert.All(data.Activities, item => { Assert.Contains(item.ContactId.GetValueOrDefault(), contacts); Assert.Contains(item.CompanyId.GetValueOrDefault(), companies); Assert.Contains(item.OwnerId, members); });
    }

    [Fact]
    public async Task EverySeedRecordPassesItsProductionValidator()
    {
        var data = SeedData.CreateSnapshot();
        foreach (var item in data.Contacts) Assert.Empty(await Validate(new ContactValidator(), item));
        foreach (var item in data.Companies) Assert.Empty(await Validate(new CompanyValidator(), item));
        foreach (var item in data.Deals) Assert.Empty(await Validate(new DealValidator(), item));
        foreach (var item in data.Tasks) Assert.Empty(await Validate(new TaskValidator(), item));
    }

    [Fact]
    public void NormalizationGeneratesIdsPreservesEditsAndDoesNotPersistOrMutateSeed()
    {
        var data = SeedData.CreateSnapshot();
        var original = JsonSerializer.Serialize(data);
        var contact = CrmNormalization.Normalize(data.Contacts[0] with { Id = Guid.Empty, Name = "  Ada Lovelace  ", Email = " ADA@EXAMPLE.COM ", Status = ContactStatus.Qualified, Tags = [" Demo ", "demo"] });
        Assert.NotEqual(Guid.Empty, contact.Id); Assert.Equal("Ada Lovelace", contact.Name);
        Assert.Equal("ada@example.com", contact.Email); Assert.Equal(ContactStatus.Qualified, contact.Status); Assert.Equal(new[] { "Demo" }, contact.Tags);
        var company = CrmNormalization.Normalize(data.Companies[0] with { Id = Guid.Empty, Name = "  New company " });
        var deal = CrmNormalization.Normalize(data.Deals[0] with { Id = Guid.Empty, Stage = DealStage.Proposal });
        var task = CrmNormalization.Normalize(data.Tasks[0] with { Id = Guid.Empty, Priority = TaskPriority.Low, Title = " Follow up " });
        Assert.NotEqual(Guid.Empty, company.Id); Assert.NotEqual(Guid.Empty, deal.Id); Assert.NotEqual(Guid.Empty, task.Id);
        Assert.Equal(DealStage.Proposal, deal.Stage); Assert.Equal(TaskPriority.Low, task.Priority);
        Assert.Equal(data.Contacts[0].Id, CrmNormalization.Normalize(data.Contacts[0]).Id);
        Assert.Equal(original, JsonSerializer.Serialize(data)); Assert.Equal(original, JsonSerializer.Serialize(SeedData.CreateSnapshot()));
        data.Contacts[0].Tags[0] = "visitor edit";
        Assert.NotEqual("visitor edit", SeedData.CreateSnapshot().Contacts[0].Tags[0]);
    }

    [Fact]
    public async Task ContactValidationUsesPrecisePathsAndRejectsMalformedFields()
    {
        var item = SeedData.CreateSnapshot().Contacts[0] with { Name = " ", Email = "not an email", Phone = "<script>", Status = (ContactStatus)999, LastContact = default, Tags = [new string('x', 41)], Notes = new string('x', 4001) };
        var errors = await Validate(new ContactValidator(), item);
        foreach (var path in new[] { "/name", "/email", "/phone", "/status", "/lastContact", "/tags/0", "/notes" }) Assert.Contains(errors, error => error.Path == path);
        Assert.NotEmpty(await Validate(new ContactValidator(), item with { Email = "Display Name <real@example.com>" }));
    }

    [Theory]
    [InlineData("javascript:alert(1)")] [InlineData("file:///etc/passwd")] [InlineData("https://user:password@example.com")] [InlineData("not a URL")]
    public async Task CompanyValidationRejectsUnsafeWebsiteSchemesAndCredentials(string website)
    {
        var company = SeedData.CreateSnapshot().Companies[0] with { Website = new Uri(website, UriKind.RelativeOrAbsolute) };
        Assert.Contains(await Validate(new CompanyValidator(), company), error => error.Path == "/website");
    }

    [Fact]
    public async Task NumericRangesChoicesAndDatesAreValidatedWithoutInventingServerRelationships()
    {
        var data = SeedData.CreateSnapshot();
        var errors = await Validate(new DealValidator(), data.Deals[0] with { Value = -1, Probability = 101, Stage = (DealStage)999, CloseDate = default });
        foreach (var path in new[] { "/value", "/probability", "/stage", "/closeDate" }) Assert.Contains(errors, error => error.Path == path);
        Assert.Contains(await Validate(new DealValidator(), data.Deals[0] with { Value = 1.001m }), error => error.Code == "ScalePrecisionValidator");
        Assert.Contains(await Validate(new CompanyValidator(), data.Companies[0] with { Employees = -1 }), error => error.Path == "/employees");
        Assert.Contains(await Validate(new TaskValidator(), data.Tasks[0] with { Priority = (TaskPriority)999, Type = (TaskKind)999, DueDate = default }), error => error.Path == "/dueDate");
        Assert.Empty(await Validate(new DealValidator(), data.Deals[0] with { CompanyId = Guid.NewGuid(), ContactId = null }));
    }

    [Fact]
    public async Task CancellationPreventsBusinessValidationWork()
    {
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new ContactValidator().ValidateAsync(SeedData.CreateSnapshot().Contacts[0], new DefaultHttpContext(), cancellation.Token));
    }

    private static ValueTask<IReadOnlyList<MutationValidationError>> Validate<T>(IMutationValidator<T> validator, T input) => validator.ValidateAsync(input, new DefaultHttpContext(), CancellationToken.None);
}
