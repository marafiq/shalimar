namespace Shalimar.Crm;

public sealed record Company(Guid Id, string Name, string Industry, Uri Website, string Location, Guid OwnerId, int Employees, decimal AnnualRevenue);

public sealed record CompaniesProps(CrmSnapshot Data);
