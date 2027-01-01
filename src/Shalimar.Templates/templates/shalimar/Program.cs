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

var app = builder.Build();
app.UseShalimar();
app.UseShalimarVite(app.Environment);

app.MapGet("/", (HttpContext http) => http.RenderPage(new HomeProps("Welcome to Shalimar"), "Shalimar App"))
    .AsComponent<HomeProps>();
app.MapGet("/examples/{id}", (HttpContext http, string id) =>
    http.RenderPage(new ExampleProps(id, http.Request.Query["q"].ToString()), "Example " + id))
    .AsComponent<ExampleProps>();

app.Run();
