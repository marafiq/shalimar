namespace Shalimar.Crm;

public static partial class CrmNormalization
{
    public static CrmTask Normalize(CrmTask value) => value with { Id = Id(value.Id), Title = value.Title.Trim() };
}
