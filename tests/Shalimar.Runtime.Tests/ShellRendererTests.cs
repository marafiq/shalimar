using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class ShellRendererTests
{
    [Fact]
    public async Task DocumentUsesInertBootstrapAndDevelopmentAssets()
    {
        await using var fixture = await PageServer.Start();
        var html = await fixture.Client.GetStringAsync("/page");
        Assert.Contains("src=\"/@vite/client\"", html);
        Assert.Contains("src=\"/Client/main.tsx\"", html);
        Assert.Contains("id=\"__SHALIMAR_PAGE__\" type=\"application/json\"", html);
        Assert.DoesNotContain("window.__SHALIMAR", html);
        Assert.Equal("pageProps", Bootstrap(html).GetProperty("component").GetString());
    }

    internal static JsonElement Bootstrap(string html)
    {
        var match = Regex.Match(html, "<script id=\"__SHALIMAR_PAGE__\" type=\"application/json\">([\\s\\S]*?)</script>");
        Assert.True(match.Success);
        return JsonDocument.Parse(match.Groups[1].Value).RootElement.Clone();
    }
}

internal sealed class PageServer(WebApplication app, HttpClient client, string? directory) : IAsyncDisposable
{
    internal HttpClient Client { get; } = client;
    internal WebApplication App { get; } = app;
    internal static async Task<PageServer> Start(Action<WebApplicationBuilder>? configure = null,
        Action<WebApplication>? map = null, string? manifest = null, bool production = false,
        Action<ShalimarOptions<AppContext>>? optionsConfigure = null, string? pathBase = null)
    {
        var directory = Path.Combine(Path.GetFullPath("TestResults"), "pages", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var webRoot = Path.Combine(directory, "wwwroot");
        Directory.CreateDirectory(webRoot);
        if (manifest != null)
        {
            Directory.CreateDirectory(Path.Combine(webRoot, "dist", ".vite"));
            await File.WriteAllTextAsync(Path.Combine(webRoot, "dist", ".vite", "manifest.json"), manifest);
        }
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = production ? Environments.Production : Environments.Development,
            ContentRootPath = directory,
            WebRootPath = webRoot,
            ApplicationName = typeof(PageServer).Assembly.GetName().Name
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddShalimar<AppContext>(options =>
        {
            options.AssetVersion = "tests-v1";
            options.ContextFactory = (_, http) => new AppContext("server");
            optionsConfigure?.Invoke(options);
        });
        configure?.Invoke(builder);
        var app = builder.Build();
        app.UseExceptionHandler(errors => errors.Run(async http =>
        {
            http.Response.StatusCode = 500;
            await http.Response.WriteAsync("sanitized-by-application");
        }));
        if (pathBase != null) app.UsePathBase(pathBase);
        app.UseShalimar();
        app.MapGet("/page", (HttpContext http) => { return http.RenderPage(new PageProps("fresh"), "A page"); }).AsComponent<PageProps>();
        map?.Invoke(app);
        try { await app.StartAsync(); }
        catch { await app.DisposeAsync(); Directory.Delete(directory, true); throw; }
        return new PageServer(app, new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(app.Urls.Single()) }, directory);
    }
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.StopAsync();
        await App.DisposeAsync();
        if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}

public sealed record AppContext(string Source);
public sealed record PageProps(string Message);
