using ShalimarApp;
using Shalimar;
using Shalimar.Vite;

var builder = WebApplication.CreateBuilder(args);

// Add Shalimar services with context factory
builder.Services.AddShalimar<AppContextModel>(options =>
{
    options.ContextFactory = (sp, http) => new AppContextModel
    {
        Environment = builder.Environment.EnvironmentName,
        RequestPath = http.Request.Path.ToString()
    };
});

// Enable Vite proxying + HMR in Development
builder.Services.AddShalimarVite();
builder.Services.AddScoped<IMutationValidator<QuoteRequest>, QuoteValidator>();

var app = builder.Build();
app.UseShalimar();
app.UseShalimarVite(app.Environment);
app.MapShalimarMutationTokenEndpoint();

// This public example calculates a quote only. Protect state-changing application
// operations with your normal authentication and authorization policies.
app.MapMutation<QuoteRequest, QuoteResponse, QuoteRejection>("quoteOrder", "/quotes/{catalog}",
    (request, http, cancellationToken) =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(http.Request.RouteValues["catalog"]?.ToString(), "demo", StringComparison.Ordinal) ||
            request.Lines.Any(line => line.Product != "notebook"))
            return ValueTask.FromResult(MutationResult<QuoteResponse, QuoteRejection>.Rejected(new("unavailable", "This product is unavailable.")));
        var count = request.Lines.Sum(line => line.Quantity);
        return ValueTask.FromResult(MutationResult<QuoteResponse, QuoteRejection>.Success(new(request.Customer.Name, count, count * 4.50m)));
    });

app.MapGet("/", (HttpContext http) => http.RenderPage(new HomeProps("Welcome to Shalimar"), "Shalimar App"))
    .AsComponent<HomeProps>();
app.MapGet("/examples/{id}", (HttpContext http, string id) =>
    http.RenderPage(new ExampleProps(id, http.Request.Query["q"].ToString()), "Example " + id))
    .AsComponent<ExampleProps>();

app.Run();
