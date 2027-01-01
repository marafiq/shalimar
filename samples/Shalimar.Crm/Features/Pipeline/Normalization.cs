namespace Shalimar.Crm;

public static partial class CrmNormalization
{
    public static Deal Normalize(Deal value) => value with { Id = Id(value.Id), Name = value.Name.Trim(), Notes = value.Notes.Trim() };
}
