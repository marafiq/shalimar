namespace Shalimar.Crm;

public static partial class CrmNormalization
{
    private static Guid Id(Guid value) => value == Guid.Empty ? Guid.NewGuid() : value;
}
