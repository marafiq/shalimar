namespace Shalimar.Crm;

public static partial class CrmNormalization
{
    public static Contact Normalize(Contact value) => value with
    {
        Id = Id(value.Id), Name = value.Name.Trim(), Email = value.Email.Trim().ToLowerInvariant(), Phone = value.Phone.Trim(), Role = value.Role.Trim(), Notes = value.Notes.Trim(),
        Tags = value.Tags.Select(tag => tag.Trim()).Where(tag => tag.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
    };
}
