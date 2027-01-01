using System.Text.Json.Serialization;
using Shalimar;

namespace Shalimar.Crm;

public sealed record Deal(Guid Id, string Name, Guid? CompanyId, Guid? ContactId, DealStage Stage, Guid OwnerId, DateOnly CloseDate, string Notes, decimal Value, int Probability);

[JsonConverter(typeof(ShalimarEnumConverter<DealStage>))]
public enum DealStage { Lead, Qualified, Proposal, Negotiation, Won, Lost }

public sealed record DealStageOption(DealStage Value, string Label, bool IsClosed, bool IsWon, int DefaultProbability);

public sealed record PipelineProps(CrmSnapshot Data);
