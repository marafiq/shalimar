using System.Text.Json;
using Xunit;
namespace Shalimar.SourceGenerator.Tests;

public sealed class RouteSelectionParityTests
{
    [Theory]
    [InlineData("/users/new", "/users/{id}", "/users/new", "First")]
    [InlineData("/users/new", "/users/{id}", "/users/alice", "Second")]
    [InlineData("/users/new", "/users/{id?}", "/users/new", "First")]
    [InlineData("/users/new", "/users/{id?}", "/users", "Second")]
    [InlineData("/users/new", "/users/{**rest}", "/users/new", "First")]
    [InlineData("/users/new", "/users/{**rest}", "/users/alice/settings", "Second")]
    [InlineData("/users/{id}", "/users/{**rest}", "/users/alice", "First")]
    [InlineData("/users/{id}", "/users/{**rest}", "/users/alice/settings", "Second")]
    [InlineData("/users/{id}", "/users/{**rest}", "/users", "Second")]
    [InlineData("/users/NEW", "/users/{id}", "/users/new", "First")]
    [InlineData("/users/new", "/users/{name=home}", "/users", "Second")]
    [InlineData("/users/new", "/users/{name=home}", "/users/new", "First")]
    [InlineData("/tenants/{tenant}/new", "/tenants/{other}/{id}", "/tenants/acme/new", "First")]
    [InlineData("/tenants/{tenant}/new", "/tenants/{other}/{id}", "/tenants/acme/alice", "Second")]
    [InlineData("/users/new/", "/users/{id}", "/users/new/", "First")]
    [InlineData("/users/{id}", "/users/new", "/users/new", "Second")]
    [InlineData("/users/{**rest}", "/users/{id}", "/users/alice", "Second")]
    public async Task AdmittedOverlapsSelectSameComponent(string first, string second, string path, string feature)
    {
        const string declarations = """
            public record FirstProps(string Value);
            public record SecondProps(string Value);
            public static class HttpFixture {
                public static string Request(string path) => RequestAsync(path).GetAwaiter().GetResult();
                private static async System.Threading.Tasks.Task<string> RequestAsync(string path) {
                    var builder = WebApplication.CreateBuilder();
                    builder.WebHost.UseSetting("urls", "http://127.0.0.1:0");
                    await using var app = builder.Build();
                    Fixture.Map(app);
                    await app.StartAsync();
                    try {
                        using var client = new System.Net.Http.HttpClient {
                            BaseAddress = new Uri(System.Linq.Enumerable.Single(app.Urls))
                        };
                        using var response = await client.GetAsync(path);
                        return ((int)response.StatusCode) + ":" + await response.Content.ReadAsStringAsync();
                    }
                    finally { await app.StopAsync(); }
                }
            }
            """;
        var endpoints = $"app.MapGet({JsonSerializer.Serialize(first)}, () => \"Features/First/route.tsx\").AsComponent<FirstProps>();\n" +
                        $"app.MapGet({JsonSerializer.Serialize(second)}, () => \"Features/Second/route.tsx\").AsComponent<SecondProps>();";
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(declarations, endpoints));
        result.AssertSuccess();
        var expected = $"Features/{feature}/route.tsx";
        Assert.Equal("200:" + expected, GeneratorTestHarness.ExecuteJson(result, "HttpFixture", "Request", path));
        var client = result.TypeScript["shalimar-routes.g.ts"] + $$"""

            import {createRootRoute, createRoute, createRouter, createMemoryHistory} from '@tanstack/react-router';
            const root = createRootRoute();
            const children = routes.children.map(node => createRoute({
                getParentRoute: () => root, path: node.path, staticData: { file: node.file }
            }));
            const router = createRouter({
                routeTree: root.addChildren(children),
                history: createMemoryHistory({initialEntries: [{{JsonSerializer.Serialize(path)}}]})
            });
            const match = router.matchRoutes({{JsonSerializer.Serialize(path)}}).at(-1);
            console.log(router.routesById[match.routeId].options.staticData.file);
            """;
        Assert.Equal(expected, await GeneratorTestHarness.ExecuteTypeScript(client));
    }
}
