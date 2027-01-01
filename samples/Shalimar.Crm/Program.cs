using Shalimar;
using Shalimar.Crm;
using Shalimar.Vite;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddShalimar<CrmContext>(options =>
    options.ContextFactory = (_, _) => new CrmContext("Acme Studio", true));
builder.Services.AddShalimarVite();
builder.Services.AddScoped<IMutationValidator<Contact>, ContactValidator>();
builder.Services.AddScoped<IMutationValidator<Company>, CompanyValidator>();
builder.Services.AddScoped<IMutationValidator<Deal>, DealValidator>();
builder.Services.AddScoped<IMutationValidator<CrmTask>, TaskValidator>();

var app = builder.Build();
app.UseExceptionHandler(error => error.Run(async http =>
{
    http.Response.StatusCode = 500;
    await http.Response.WriteAsync("The demo could not complete this request.", http.RequestAborted);
}));
app.UseShalimar();
app.UseShalimarVite(app.Environment);
app.MapShalimarMutationTokenEndpoint();
app.MapGet("/health", () => Results.Ok(new { status = "ok", demo = true }));

app.MapGet("/", (HttpContext http) => http.RenderPage(new DashboardProps(SeedData.CreateSnapshot()), "Overview · Shalimar CRM")).AsComponent<DashboardProps>();
app.MapGet("/contacts", (HttpContext http) => http.RenderPage(new ContactsProps(SeedData.CreateSnapshot()), "Contacts · Shalimar CRM")).AsComponent<ContactsProps>();
app.MapGet("/companies", (HttpContext http) => http.RenderPage(new CompaniesProps(SeedData.CreateSnapshot()), "Companies · Shalimar CRM")).AsComponent<CompaniesProps>();
app.MapGet("/pipeline", (HttpContext http) => http.RenderPage(new PipelineProps(SeedData.CreateSnapshot()), "Pipeline · Shalimar CRM")).AsComponent<PipelineProps>();
app.MapGet("/tasks", (HttpContext http) => http.RenderPage(new TasksProps(SeedData.CreateSnapshot()), "Tasks · Shalimar CRM")).AsComponent<TasksProps>();
app.MapGet("/reports", (HttpContext http) => http.RenderPage(new ReportsProps(SeedData.CreateSnapshot()), "Reports · Shalimar CRM")).AsComponent<ReportsProps>();
app.MapGet("/settings", (HttpContext http) => http.RenderPage(new SettingsProps(SeedData.CreateSnapshot()), "Settings · Shalimar CRM")).AsComponent<SettingsProps>();

// Public demo operations validate and normalize only. They never store records or send messages.
app.MapMutation<Contact, Contact, CrmError>("saveContact", "/demo/contacts", (request, _, token) =>
{
    token.ThrowIfCancellationRequested();
    return ValueTask.FromResult(MutationResult<Contact, CrmError>.Success(CrmNormalization.Normalize(request)));
});
app.MapMutation<Company, Company, CrmError>("saveCompany", "/demo/companies", (request, _, token) =>
{
    token.ThrowIfCancellationRequested();
    return ValueTask.FromResult(MutationResult<Company, CrmError>.Success(CrmNormalization.Normalize(request)));
});
app.MapMutation<Deal, Deal, CrmError>("saveDeal", "/demo/deals", (request, _, token) =>
{
    token.ThrowIfCancellationRequested();
    return ValueTask.FromResult(MutationResult<Deal, CrmError>.Success(CrmNormalization.Normalize(request)));
});
app.MapMutation<CrmTask, CrmTask, CrmError>("saveTask", "/demo/tasks", (request, _, token) =>
{
    token.ThrowIfCancellationRequested();
    return ValueTask.FromResult(MutationResult<CrmTask, CrmError>.Success(CrmNormalization.Normalize(request)));
});
app.MapFallback(() => Results.Content("""
    <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
    <title>Page not found · Shalimar CRM</title>
    <body style="margin:0;background:#f6f7f9;color:#17221e;font:16px system-ui;min-height:100vh;display:grid;place-items:center">
    <main style="padding:32px;text-align:center"><p>SHALIMAR CRM</p><h1>Page not found</h1>
    <p>This page may have moved, or the address is incomplete.</p><a href="/" style="color:#146c52">Return to dashboard</a></main></body></html>
    """, "text/html", statusCode: StatusCodes.Status404NotFound));
app.Run();
