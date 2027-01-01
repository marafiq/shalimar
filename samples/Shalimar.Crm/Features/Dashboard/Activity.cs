using System.Text.Json.Serialization;
using Shalimar;

namespace Shalimar.Crm;

public sealed record Activity(Guid Id, ActivityKind Kind, string Title, string Detail, DateOnly Date, Guid? ContactId, Guid? CompanyId, Guid OwnerId);

[JsonConverter(typeof(ShalimarEnumConverter<ActivityKind>))]
public enum ActivityKind { Meeting, Email, Call, Note, Deal }

public sealed record DashboardProps(CrmSnapshot Data);
