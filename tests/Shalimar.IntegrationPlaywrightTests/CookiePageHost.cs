using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Shalimar;

namespace Shalimar.IntegrationPlaywrightTests;

/// <summary>Test-only auth host using the actual packaged application's production JS.</summary>
internal sealed class CookiePageHost(WebApplication app) : IAsyncDisposable
{
    internal string BaseUrl => app.Urls.Single();
    internal ConcurrentQueue<(string Path, bool Page, string User)> Requests { get; } = new();
    internal ConcurrentQueue<string> MutationUsers { get; } = new();
    internal static async Task<CookiePageHost> StartAsync()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Shalimar.slnx"))) root = root.Parent;
        var webroot = Environment.GetEnvironmentVariable("SHALIMAR_COOKIE_WEBROOT") ?? Path.Combine(root?.FullName ?? throw new InvalidOperationException("Repository not found"), "src", "Shalimar.IntegrationApp", "wwwroot");
        if (!File.Exists(Path.Combine(webroot, "dist", ".vite", "manifest.json")))
            throw new InvalidOperationException("Build the production IntegrationApp assets before cookie browser tests.");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production", WebRootPath = webroot,
            ApplicationName = typeof(CookiePageHost).Assembly.GetName().Name });
        builder.WebHost.UseSetting("urls", "http://127.0.0.1:0");
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options => options.LoginPath = "/login");
        builder.Services.AddAuthorization();
        builder.Services.AddShalimar<AppContextModel>(options => options.ContextFactory = (_, http) =>
            new AppContextModel(http.User.Identity?.Name ?? "anonymous", http.Request.Path));
        var app = builder.Build();
        var host = new CookiePageHost(app);
        app.UseShalimar(); app.UseAuthentication();
        app.Use(async (http, next) => {
            host.Requests.Enqueue((http.Request.Path, http.Request.Headers.Accept.ToString().Contains("application/vnd.shalimar.page.v1+json", StringComparison.Ordinal), http.User.Identity?.Name ?? "anonymous"));
            await next(http);
        });
        app.UseAuthorization();
        app.MapShalimarMutationTokenEndpoint();
        app.MapMutation<BrowserQuoteRequest, BrowserQuoteResponse, BrowserQuoteRejection>("quoteOrder", "/quotes/{catalog}",
            (request, http, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                host.MutationUsers.Enqueue(http.User.Identity!.Name!);
                var count = request.Lines.Sum(line => line.Quantity);
                return ValueTask.FromResult(MutationResult<BrowserQuoteResponse, BrowserQuoteRejection>.Success(
                    new(request.Customer.Name, count, count * 4.50m)));
            }).RequireAuthorization();
        app.MapGet("/", (HttpContext http) => http.RenderPage(new HomeProps("Welcome " + (http.User.Identity?.Name ?? "anonymous")), "Home")).AsComponent<HomeProps>();
        app.MapGet("/examples/{id}", (HttpContext http, string id) => http.RenderPage(
            new ExampleProps(id, http.User.Identity!.Name + "|" + http.Request.Query["q"]), "Example " + id)).AsComponent<ExampleProps>().RequireAuthorization();
        app.MapGet("/login", (HttpContext http) => {
            var target = http.Request.Query["ReturnUrl"].ToString();
            if (!target.StartsWith('/') || target.StartsWith("//")) target = "/examples/one";
            var query = WebUtility.HtmlEncode(Uri.EscapeDataString(target));
            return Results.Content("<!doctype html><title>Sign in</title><h1>Sign in</h1>" +
                $"<form method='post' action='/test-sign-in/Ada?returnUrl={query}'><button>Sign in as Ada</button></form>" +
                $"<form method='post' action='/test-sign-in/Grace?returnUrl={query}'><button>Sign in as Grace</button></form>", "text/html");
        });
        app.MapPost("/test-sign-in/{user}", async (HttpContext http, string user) => {
            if (user is not ("Ada" or "Grace")) return Results.BadRequest();
            await http.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], CookieAuthenticationDefaults.AuthenticationScheme)));
            var target = http.Request.Query["returnUrl"].ToString();
            return Results.LocalRedirect(target.StartsWith('/') && !target.StartsWith("//") ? target : "/");
        });
        app.MapPost("/test-sign-out", async (HttpContext http) => { await http.SignOutAsync(); return Results.NoContent(); });
        await app.StartAsync(); return host;
    }
    public async ValueTask DisposeAsync() { await app.StopAsync(); await app.DisposeAsync(); }
    private sealed record HomeProps(string Message);
    private sealed record ExampleProps(string Id, string Query);
    private sealed record AppContextModel(string Environment, string RequestPath);
}

internal sealed record BrowserQuoteRequest(BrowserQuoteCustomer Customer, IReadOnlyList<BrowserQuoteLine> Lines, Dictionary<string, string?> Notes);
internal sealed record BrowserQuoteCustomer(string Name, string? Email);
internal sealed record BrowserQuoteLine(string Product, int Quantity);
internal sealed record BrowserQuoteResponse(string CustomerName, int ItemCount, decimal Total);
internal sealed record BrowserQuoteRejection(string Code, string Message);
