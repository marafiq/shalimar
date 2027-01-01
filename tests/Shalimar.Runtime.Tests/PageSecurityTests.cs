using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class PageSecurityTests
{
    [Fact]
    public async Task AuthorizationRunsBeforeHandlerAndContextFactoryForBothRepresentations()
    {
        var contexts = 0;
        var executions = 0;
        await using var fixture = await PageServer.Start(optionsConfigure: options => options.ContextFactory = (_, http) =>
        {
            Interlocked.Increment(ref contexts);
            return new AppContext(http.User.Identity!.Name!);
        }, configure: builder =>
        {
            builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("test", _ => { });
            builder.Services.AddAuthorization(options => options.AddPolicy("admin", policy => policy.RequireRole("admin")));
        }, map: app =>
        {
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapGet("/private", (HttpContext http) =>
            {
                Interlocked.Increment(ref executions);
                return http.RenderPage(new PageProps("secret"));
            }).RequireAuthorization().AsComponent<PageProps>();
            app.MapGet("/admin", (HttpContext http) => { return http.RenderPage(new PageProps("admin-secret")); }).RequireAuthorization("admin").AsComponent<PageProps>();
        });
        using var deniedHtml = await fixture.Client.GetAsync("/private");
        using var deniedJson = await PageProtocolTests.SendPage(fixture.Client, "/private");
        foreach (var denied in new[] { deniedHtml, deniedJson })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
            PageProtocolTests.Private(denied);
            Assert.DoesNotContain("secret", await denied.Content.ReadAsStringAsync());
        }
        Assert.Equal(0, executions);
        Assert.Equal(0, contexts);
        fixture.Client.DefaultRequestHeaders.Add("X-Test-User", "alice");
        using var forbidden = await PageProtocolTests.SendPage(fixture.Client, "/admin");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        PageProtocolTests.Private(forbidden);
        Assert.Equal(0, contexts);
        using var allowed = await PageProtocolTests.SendPage(fixture.Client, "/private");
        var page = await PageProtocolTests.Json(allowed);
        Assert.Equal("alice", page.GetProperty("context").GetProperty("source").GetString());
        Assert.Equal(1, executions);
        Assert.Equal(1, contexts);
        var html = await fixture.Client.GetStringAsync("/private");
        Assert.Equal("secret", ShellRendererTests.Bootstrap(html).GetProperty("props").GetProperty("message").GetString());
        Assert.Equal(2, executions);
        Assert.Equal(2, contexts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OutputCachingCannotStoreComponentResponses(bool cacheAfterMarker)
    {
        var executions = 0;
        await using var fixture = await PageServer.Start(optionsConfigure: options => options.ContextFactory = (_, http) => new AppContext(http.Request.Headers["X-Test-User"].ToString()),
            configure: builder => builder.Services.AddOutputCache(options => options.AddBasePolicy(policy => policy.Cache())), map: app =>
        {
            app.UseOutputCache();
            var endpoint = app.MapGet("/cached", (HttpContext http) => { return http.RenderPage(new PageProps(Interlocked.Increment(ref executions).ToString())); });
            if (cacheAfterMarker) { endpoint.AsComponent<PageProps>(); endpoint.CacheOutput(); }
            else { endpoint.CacheOutput(); endpoint.AsComponent<PageProps>(); }
        });
        var first = ShellRendererTests.Bootstrap(await fixture.Client.GetStringAsync("/cached"));
        var second = ShellRendererTests.Bootstrap(await fixture.Client.GetStringAsync("/cached"));
        fixture.Client.DefaultRequestHeaders.Add("X-Test-User", "alice");
        using var data = await PageProtocolTests.SendPage(fixture.Client, "/cached");
        Assert.Equal("1", first.GetProperty("props").GetProperty("message").GetString());
        Assert.Equal("2", second.GetProperty("props").GetProperty("message").GetString());
        Assert.Equal("3", (await PageProtocolTests.Json(data)).GetProperty("props").GetProperty("message").GetString());
        PageProtocolTests.Private(data);
        Assert.Equal("alice", (await PageProtocolTests.Json(data)).GetProperty("context").GetProperty("source").GetString());
        fixture.Client.DefaultRequestHeaders.Remove("X-Test-User");
        fixture.Client.DefaultRequestHeaders.Add("X-Test-User", "bob");
        using var otherUser = await PageProtocolTests.SendPage(fixture.Client, "/cached");
        var otherPage = await PageProtocolTests.Json(otherUser);
        Assert.Equal("bob", otherPage.GetProperty("context").GetProperty("source").GetString());
        Assert.Equal("4", otherPage.GetProperty("props").GetProperty("message").GetString());
    }

    [Fact]
    public async Task PageRenderingDoesNotReplaceExplicitErrorStatus()
    {
        await using var fixture = await PageServer.Start(map: app => app.MapGet("/denied", (HttpContext http) =>
        {
            http.Response.StatusCode = 403;
            return http.RenderPage(new PageProps("not exposed"));
        }).AsComponent<PageProps>());
        using var response = await PageProtocolTests.SendPage(fixture.Client, "/denied", "wrong-version");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AsyncContextFactoryReceivesCancellationAndDoesNotPoisonLaterPages()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var fixture = await PageServer.Start(optionsConfigure: options =>
        {
            options.ContextFactory = null;
            options.ContextFactoryAsync = async (_, http, token) =>
            {
                Assert.Equal(http.RequestAborted, token);
                if (http.Request.Path == "/slow")
                {
                    entered.TrySetResult();
                    try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
                    catch (OperationCanceledException) { cancelled.TrySetResult(); throw; }
                }
                return new AppContext("async");
            };
        }, map: app => app.MapGet("/slow", (HttpContext http) => { return http.RenderPage(new PageProps("never")); }).AsComponent<PageProps>());
        using var cancellation = new CancellationTokenSource();
        var request = fixture.Client.GetAsync("/slow", cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));
        using var after = await PageProtocolTests.SendPage(fixture.Client, "/page");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Equal("async", (await PageProtocolTests.Json(after)).GetProperty("context").GetProperty("source").GetString());
    }

    [Fact]
    public void SyncAndAsyncFactoriesCannotBothBeConfigured()
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddShalimar<AppContext>(options =>
        {
            options.ContextFactory = (_, _) => new AppContext("sync");
            options.ContextFactoryAsync = (_, _, _) => ValueTask.FromResult(new AppContext("async"));
        }));
    }

    private sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var user)) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, user.ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
