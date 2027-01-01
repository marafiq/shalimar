using System.Text.Json.Serialization;
using Shalimar;

namespace Shalimar.Crm;

public sealed record Contact(Guid Id, string Name, string Email, string Phone, string Role, Guid? CompanyId, ContactStatus Status, Guid OwnerId, DateOnly LastContact, string Notes, string[] Tags);

[JsonConverter(typeof(ShalimarEnumConverter<ContactStatus>))]
public enum ContactStatus { Lead, Qualified, Customer, Inactive }

public sealed record ContactsProps(CrmSnapshot Data);
