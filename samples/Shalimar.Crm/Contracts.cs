using System.Text.Json.Serialization;
using Shalimar;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Shalimar.Crm;

public sealed record CrmContext(string Workspace, bool IsDemo);
public sealed record CrmSnapshot(Contact[] Contacts, Company[] Companies, Deal[] Deals, CrmTask[] Tasks, Activity[] Activities, TeamMember[] Members, DateOnly Today, CrmOptions Options);
public sealed record Contact(Guid Id, string Name, string Email, string Phone, string Role, Guid? CompanyId, ContactStatus Status, Guid OwnerId, DateOnly LastContact, string Notes, string[] Tags);
public sealed record Company(Guid Id, string Name, string Industry, Uri Website, string Location, Guid OwnerId, int Employees, decimal AnnualRevenue);
public sealed record Deal(Guid Id, string Name, Guid? CompanyId, Guid? ContactId, DealStage Stage, Guid OwnerId, DateOnly CloseDate, string Notes, decimal Value, int Probability);
public sealed record CrmTask(Guid Id, string Title, TaskKind Type, TaskPriority Priority, DateOnly DueDate, Guid? ContactId, Guid OwnerId, bool Completed);
public sealed record Activity(Guid Id, ActivityKind Kind, string Title, string Detail, DateOnly Date, Guid? ContactId, Guid? CompanyId, Guid OwnerId);
public sealed record TeamMember(Guid Id, string Name, string Initials, MemberColor Color);
public sealed record CrmError(string Code, string Message);
public sealed record DashboardProps(CrmSnapshot Data);
public sealed record ContactsProps(CrmSnapshot Data);
public sealed record CompaniesProps(CrmSnapshot Data);
public sealed record PipelineProps(CrmSnapshot Data);
public sealed record TasksProps(CrmSnapshot Data);
public sealed record ReportsProps(CrmSnapshot Data);
public sealed record SettingsProps(CrmSnapshot Data);

[JsonConverter(typeof(ShalimarEnumConverter<ContactStatus>))]
public enum ContactStatus { Lead, Qualified, Customer, Inactive }
[JsonConverter(typeof(ShalimarEnumConverter<DealStage>))]
public enum DealStage { Lead, Qualified, Proposal, Negotiation, Won, Lost }
[JsonConverter(typeof(ShalimarEnumConverter<TaskKind>))]
public enum TaskKind { Call, Email, Meeting, [Display(Name = "Follow-up")] FollowUp }
[JsonConverter(typeof(ShalimarEnumConverter<TaskPriority>))]
public enum TaskPriority { Low, Medium, High }
[JsonConverter(typeof(ShalimarEnumConverter<ActivityKind>))]
public enum ActivityKind { Meeting, Email, Call, Note, Deal }
[JsonConverter(typeof(ShalimarEnumConverter<MemberColor>))]
public enum MemberColor { Emerald, Blue, Amber, Rose }
public sealed record CrmOption<T>(T Value, string Label);
public sealed record CrmOptions(CrmOption<ContactStatus>[] ContactStatuses, DealStageOption[] DealStages,
    CrmOption<TaskKind>[] TaskKinds, CrmOption<TaskPriority>[] TaskPriorities,
    CrmOption<ActivityKind>[] ActivityKinds, CrmOption<MemberColor>[] MemberColors)
{
    public static CrmOptions Create() => new(Options<ContactStatus>(), Stages(), Options<TaskKind>(), Options<TaskPriority>(), Options<ActivityKind>(), Options<MemberColor>());
    private static DealStageOption[] Stages() => Enum.GetValues<DealStage>().Select(value => new DealStageOption(value, value.ToString(),
        value is DealStage.Won or DealStage.Lost, value == DealStage.Won, value switch
        { DealStage.Lead => 20, DealStage.Qualified => 40, DealStage.Proposal => 60, DealStage.Negotiation => 80, DealStage.Won => 100, DealStage.Lost => 0, _ => throw new ArgumentOutOfRangeException(nameof(value)) })).ToArray();
    private static CrmOption<T>[] Options<T>() where T : struct, Enum => Enum.GetValues<T>().Select(value =>
        new CrmOption<T>(value, typeof(T).GetField(value.ToString())!.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString())).ToArray();
}

public sealed record DealStageOption(DealStage Value, string Label, bool IsClosed, bool IsWon, int DefaultProbability);
