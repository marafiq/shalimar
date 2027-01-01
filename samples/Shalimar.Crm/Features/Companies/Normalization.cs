namespace Shalimar.Crm;

public static partial class CrmNormalization
{
    public static Company Normalize(Company value) => value with
    {
        Id = Id(value.Id), Name = value.Name.Trim(), Industry = value.Industry.Trim(), Location = value.Location.Trim()
    };
}
