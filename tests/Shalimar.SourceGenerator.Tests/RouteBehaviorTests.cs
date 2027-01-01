using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class RouteBehaviorTests
{
    [Fact]
    public async Task GeneratedClientPathReachesRealAspNetEndpoint()
    {
        var result = GeneratorTestHarness.Run("""
            using System;
            using System.Linq;
            using System.Net.Http;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Hosting;
            using Microsoft.AspNetCore.Http;
            using Shalimar;
            public record RootProps(string Message);
            public static class HttpFixture {
                public static string Request(string path) => RequestAsync(path).GetAwaiter().GetResult();
                private static async System.Threading.Tasks.Task<string> RequestAsync(string path) {
                    var builder = WebApplication.CreateBuilder();
                    builder.WebHost.UseUrls("http://127.0.0.1:0");
                    await using var app = builder.Build();
                    var group = app.MapGroup("/api");
                    group.MapGet("/orders/{id:int}", (int id) => Results.Text(id.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                        .AsComponent<RootProps>();
                    await app.StartAsync();
                    try {
                        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                        return await client.GetStringAsync(path);
                    }
                    finally { await app.StopAsync(); }
                }
            }
            """);
        result.AssertSuccess();
        var path = await GeneratorTestHarness.ExecuteTypeScript(result.TypeScript["shalimar-paths.g.ts"] +
            "\nconsole.log(paths.rootProps({ id: 42 }));");
        Assert.Equal("/api/orders/42", path);
        Assert.Equal("42", GeneratorTestHarness.ExecuteJson(result, "HttpFixture", "Request", path));
    }

    [Theory]
    [InlineData("/orders/{id:int}", "{ id: 42 }", "42", "/orders/42")]
    [InlineData("/orders/{id:long}", "{ id: 9223372036854775807n }", "long.MaxValue", "/orders/9223372036854775807")]
    [InlineData("/search/{term?}", "{}", "", "/search")]
    [InlineData("/search/{term?}", "{ term: 'hello world' }", "\"hello world\"", "/search/hello%20world")]
    [InlineData("/pages/{page:int=1}", "{}", "", "/pages")]
    [InlineData("/files/{**path}", "{ path: 'a b/c' }", "\"a b/c\"", "/files/a%20b/c")]
    [InlineData("/files/{*path}", "{ path: 'a b/c' }", "\"a b/c\"", "/files/a%20b%2Fc")]
    public async Task GeneratedHelpersAgreeAcrossLanguages(string route, string arguments, string csharpArguments, string expected)
    {
        var source = GeneratorTestHarness.Source(
            "public record RootProps(string Message); public static class HelperFixture { public static string Get() => Shalimar.Generated.Routes.RootProps(" + csharpArguments + "); }",
            "app.MapGet(\"" + route + "\", () => \"ok\").AsComponent<RootProps>();");
        // The generated helper is intentionally referenced before generation.
        var result = GeneratorTestHarness.Run(source, allowGeneratedReferences: true);
        result.AssertSuccess();
        var paths = result.TypeScript["shalimar-paths.g.ts"];
        await GeneratorTestHarness.CheckTypeScript(paths + "\npaths.rootProps(" + arguments + ");");
        var client = await GeneratorTestHarness.ExecuteTypeScript(paths + "\nconsole.log(paths.rootProps(" + arguments + ")); ");
        var server = GeneratorTestHarness.ExecuteJson(result, "HelperFixture", "Get");
        Assert.Equal(expected, client);
        Assert.Equal(server, client);
    }

    [Fact]
    public async Task ConstantGroupPrefixAppearsInGeneratedPath()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Message);",
            "const string prefix = \"/api\"; var group = app.MapGroup(prefix); group.MapGet(\"/orders/{id:int}\", () => \"ok\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        var output = await GeneratorTestHarness.ExecuteTypeScript(result.TypeScript["shalimar-paths.g.ts"] +
            "\nconsole.log(paths.rootProps({ id: 7 }));");
        Assert.Equal("/api/orders/7", output);
    }

    [Theory]
    [InlineData("/orders/{id:custom}")]
    [InlineData("/orders/{id:int:min(1)}")]
    [InlineData("/orders/{id?}/details")]
    [InlineData("/orders/{id}-{slug}")]
    public void UnverifiedRouteShapesFailExplicitly(string route)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Message);",
            "app.MapGet(\"" + route + "\", () => \"ok\").AsComponent<RootProps>();"));
        result.AssertRejected();
    }
}
