using System.Text.Json.Serialization;
using Shalimar;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Shalimar.Crm;

public sealed record CrmContext(string Workspace, bool IsDemo);

public sealed record CrmSnapshot(Contact[] Contacts, Company[] Companies, Deal[] Deals, CrmTask[] Tasks, Activity[] Activities, TeamMember[] Members, DateOnly Today, CrmOptions Options);

public sealed record CrmError(string Code, string Message);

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

public sealed record TeamMember(Guid Id, string Name, string Initials, MemberColor Color);

[JsonConverter(typeof(ShalimarEnumConverter<MemberColor>))]
public enum MemberColor { Emerald, Blue, Amber, Rose }
