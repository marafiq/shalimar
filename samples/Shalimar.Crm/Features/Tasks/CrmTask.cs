using System.Text.Json.Serialization;
using Shalimar;
using System.ComponentModel.DataAnnotations;

namespace Shalimar.Crm;

public sealed record CrmTask(Guid Id, string Title, TaskKind Type, TaskPriority Priority, DateOnly DueDate, Guid? ContactId, Guid OwnerId, bool Completed);

[JsonConverter(typeof(ShalimarEnumConverter<TaskKind>))]
public enum TaskKind { Call, Email, Meeting, [Display(Name = "Follow-up")] FollowUp }

[JsonConverter(typeof(ShalimarEnumConverter<TaskPriority>))]
public enum TaskPriority { Low, Medium, High }

public sealed record TasksProps(CrmSnapshot Data);
