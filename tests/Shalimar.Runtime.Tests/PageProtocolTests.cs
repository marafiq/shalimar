using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class PageProtocolTests
{
    [Fact]
    public async Task HtmlAndJsonHaveIdenticalAuthoritativeEnvelope()
    {
        await using var fixture = await PageServer.Start();
        var html = await fixture.Client.GetStringAsync("/page?tab=history");
        using var response = await SendPage(fixture.Client, "/page?tab=history");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ShalimarProtocol.MediaType, response.Content.Headers.ContentType!.MediaType);
        var page = await Json(response);
        Assert.True(JsonElement.DeepEquals(ShellRendererTests.Bootstrap(html), page));
        Assert.Equal(1, page.GetProperty("protocol").GetInt32());
        Assert.Equal("page", page.GetProperty("kind").GetString());
        Assert.Equal("pageProps", page.GetProperty("component").GetString());
        Assert.Equal("/page?tab=history", page.GetProperty("url").GetString());
        Assert.Equal("server", page.GetProperty("context").GetProperty("source").GetString());
        Private(response);
    }

    [Theory]
    [InlineData("application/vnd.shalimar.page.v2+json")]
    [InlineData("application/vnd.shalimar.page.v1+json;q=0")]
    public async Task UnsupportedNegotiationIs406(string accept)
    {
        await using var fixture = await PageServer.Start();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/page");
        request.Headers.TryAddWithoutValidation("Accept", accept);
        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotAcceptable, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        Private(response);
    }

    [Fact]
    public async Task StaleAssetsRequestReloadWithoutPageData()
    {
        await using var fixture = await PageServer.Start();
        using var response = await SendPage(fixture.Client, "/page", "old-build");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var page = await Json(response);
        Assert.Equal("reload", page.GetProperty("kind").GetString());
        Assert.False(page.TryGetProperty("props", out _));
        Assert.Equal(2, page.EnumerateObject().Count());
        Private(response);
    }

    [Fact]
    public async Task MissingRoutesRedirectsAndFailuresKeepTheirStatus()
    {
        await using var fixture = await PageServer.Start(map: app =>
        {
            app.MapGet("/redirect", () => Results.Redirect("/page"));
            app.MapGet("/failure", IResult (HttpContext _) => throw new InvalidOperationException("sensitive-detail")).AsComponent<PageProps>();
        });
        using var missing = await SendPage(fixture.Client, "/missing");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Private(missing);
        using var redirect = await SendPage(fixture.Client, "/redirect");
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal("/page", redirect.Headers.Location!.OriginalString);
        Private(redirect);
        using var failure = await SendPage(fixture.Client, "/failure");
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        Assert.Equal("sanitized-by-application", await failure.Content.ReadAsStringAsync());
        Private(failure);
    }

    [Fact]
    public async Task BootstrapEscapesHostileDataAndVersionUsingSingleJsonSerializer()
    {
        const string hostile = "</script><script>alert('x')</script>\u2028\u2029";
        const string version = "</script><script>alert(1)</script>";
        await using var fixture = await PageServer.Start(optionsConfigure: options => options.AssetVersion = version, map: app =>
        {
            app.MapGet("/hostile", async (HttpContext http) => { return await http.RenderComponent(new AppContext(hostile), new PageProps(hostile), hostile); }).AsComponent<PageProps>();
        });
        var html = await fixture.Client.GetStringAsync("/hostile");
        Assert.DoesNotContain("<script>alert", html);
        Assert.DoesNotContain("\u2028", html);
        Assert.Equal(hostile, ShellRendererTests.Bootstrap(html).GetProperty("props").GetProperty("message").GetString());
        Assert.Equal(hostile, ShellRendererTests.Bootstrap(html).GetProperty("title").GetString());
        Assert.Equal(version, ShellRendererTests.Bootstrap(html).GetProperty("assetVersion").GetString());
    }

    [Fact]
    public async Task AmbientAspNetJsonConfigurationCannotChangeWireProfile()
    {
        await using var fixture = await PageServer.Start(configure: builder => builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        }), map: app =>
        {
            app.MapGet("/serializer", (HttpContext http) => { return http.RenderPage(new WireProps("named", WireState.Ready, 9223372036854775807L)); }).AsComponent<WireProps>();
        });
        using var response = await SendPage(fixture.Client, "/serializer");
        var props = (await Json(response)).GetProperty("props");
        Assert.Equal("named", props.GetProperty("displayName").GetString());
        Assert.Equal(1, props.GetProperty("state").GetInt32());
        Assert.Equal("9223372036854775807", props.GetProperty("identifier").GetString());
    }

    [Fact]
    public async Task DeclaredGenericMetadataKeyMatchesCompilerConvention()
    {
        await using var fixture = await PageServer.Start(map: app =>
            app.MapGet("/generic", (HttpContext http) => { return http.RenderPage(new GenericProps<string>("hello")); }).AsComponent<GenericProps<string>>());
        using var response = await SendPage(fixture.Client, "/generic");
        Assert.Equal("genericProps", (await Json(response)).GetProperty("component").GetString());
    }

    [Fact]
    public async Task HandlerRunsForEveryPage()
    {
        var count = 0;
        await using var fixture = await PageServer.Start(map: app =>
            app.MapGet("/count", (HttpContext http) => { return http.RenderPage(new PageProps(Interlocked.Increment(ref count).ToString())); }).AsComponent<PageProps>());
        using var first = await SendPage(fixture.Client, "/count");
        using var second = await SendPage(fixture.Client, "/count");
        Assert.Equal("1", (await Json(first)).GetProperty("props").GetProperty("message").GetString());
        Assert.Equal("2", (await Json(second)).GetProperty("props").GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("/mounted/page?q=a%20b", "/mounted/page?q=a%20b")]
    [InlineData("/mounted/", "/mounted/")]
    public async Task PathBaseAndQueryAreAuthoritativeLocalUrls(string path, string expected)
    {
        await using var fixture = await PageServer.Start(pathBase: "/mounted", map: app =>
            app.MapGet("/", (HttpContext http) => { return http.RenderPage(new PageProps("root")); }).AsComponent<PageProps>());
        using var response = await SendPage(fixture.Client, path);
        Assert.Equal(expected, (await Json(response)).GetProperty("url").GetString());
        var html = await fixture.Client.GetStringAsync(path);
        Assert.Contains("src=\"/mounted/Client/main.tsx\"", html);
        Assert.Equal(expected, ShellRendererTests.Bootstrap(html).GetProperty("url").GetString());
    }

    [Fact]
    public async Task ExplicitContextWithStringPropsRemainsUnambiguous()
    {
        await using var fixture = await PageServer.Start(map: app =>
            app.MapGet("/string", async (HttpContext http) => { return await http.RenderComponent(new AppContext("explicit"), "hello"); }).AsComponent<string>());
        using var response = await SendPage(fixture.Client, "/string");
        var page = await Json(response);
        Assert.Equal("hello", page.GetProperty("props").GetString());
        Assert.Equal("explicit", page.GetProperty("context").GetProperty("source").GetString());
    }

    internal static async Task<HttpResponseMessage> SendPage(HttpClient client, string path, string? version = "tests-v1")
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Accept", ShalimarProtocol.MediaType);
        if (version != null) request.Headers.TryAddWithoutValidation(ShalimarProtocol.VersionHeader, version);
        return await client.SendAsync(request);
    }
    internal static async Task<JsonElement> Json(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    internal static void Private(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.True(response.Headers.CacheControl.Private);
        Assert.Contains("Accept", response.Headers.Vary);
        Assert.Contains(ShalimarProtocol.VersionHeader, response.Headers.Vary);
    }
    public sealed record GenericProps<T>(T Value);
    public enum WireState { Unknown, Ready }
    public sealed record WireProps(string DisplayName, WireState State, [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Identifier);
}
