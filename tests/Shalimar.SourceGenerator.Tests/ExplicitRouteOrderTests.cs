using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class ExplicitRouteOrderTests
{
    [Theory]
    [InlineData("app.MapGet(\"/users/{id}\", () => \"parameter\").WithOrder(-1).AsComponent<ParameterProps>();")]
    [InlineData("app.MapGet(\"/users/{id}\", () => \"parameter\").AsComponent<ParameterProps>().WithOrder(-1);")]
    [InlineData("app.MapGet(\"/users/{id}\", () => \"parameter\").WithOrder(0).AsComponent<ParameterProps>();")]
    [InlineData("app.MapGroup(\"/users\").WithOrder(-1).MapGet(\"/{id}\", () => \"parameter\").AsComponent<ParameterProps>();")]
    [InlineData("var group = app.MapGroup(\"/users\").WithOrder(-1); group.MapGet(\"/{id}\", () => \"parameter\").AsComponent<ParameterProps>();")]
    [InlineData("var group = app.MapGroup(\"/users\").WithOrder(0); group.MapGet(\"/{id}\", () => \"parameter\").AsComponent<ParameterProps>();")]
    [InlineData("var endpoint = app.MapGet(\"/users/{id}\", () => \"parameter\").WithOrder(-1); endpoint.AsComponent<ParameterProps>();")]
    [InlineData("var group = app.MapGroup(\"/users\").WithOrder(-1).MapGroup(\"/nested\"); group.MapGet(\"/{id}\", () => \"parameter\").AsComponent<ParameterProps>();")]
    public void ExplicitOrderingRejectsEveryGeneratedArtifact(string endpoint)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(Declarations,
            "app.MapGet(\"/users/new\", () => \"literal\").AsComponent<LiteralProps>();" + endpoint));
        result.AssertRejected();
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Id == "SHALIMAR101" && diagnostic.GetMessage().Contains("WithOrder"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitOrderChangesRealServerSelectionButNotClientSelection(bool onGroup)
    {
        var parameterEndpoint = onGroup
            ? "var group = app.MapGroup(\"/users\").WithOrder(-1); group.MapGet(\"/{id}\", () => \"parameter\").AsComponent<ParameterProps>();"
            : "app.MapGet(\"/users/{id}\", () => \"parameter\").AsComponent<ParameterProps>().WithOrder(-1);";
        var source = GeneratorTestHarness.Source(Declarations + HttpFixture,
            "app.MapGet(\"/users/new\", () => \"literal\").AsComponent<LiteralProps>();" + parameterEndpoint);
        var rejected = GeneratorTestHarness.Run(source);
        rejected.AssertRejected();
        // Execute the ordinary ASP.NET declarations without generated artifacts. This
        // proves why the generator must reject them rather than claim route parity.
        Assert.Equal("parameter", GeneratorTestHarness.ExecuteJson(rejected, "HttpFixture", "Request"));

        var defaultOrder = GeneratorTestHarness.Run(source.Replace(".WithOrder(-1)", ""));
        defaultOrder.AssertSuccess();
        Assert.Equal("literal", GeneratorTestHarness.ExecuteJson(defaultOrder, "HttpFixture", "Request"));
        var client = defaultOrder.TypeScript["shalimar-routes.g.ts"] + """

            import {createRootRoute, createRoute, createRouter, createMemoryHistory} from '@tanstack/react-router';
            const root = createRootRoute();
            const children = routes.children.map(node => createRoute({
                getParentRoute: () => root, path: node.path, staticData: { file: node.file }
            }));
            const router = createRouter({routeTree: root.addChildren(children),
                history: createMemoryHistory({initialEntries: ['/users/new']})});
            const match = router.matchRoutes('/users/new').at(-1);
            console.log(router.routesById[match.routeId].options.staticData.file);
            """;
        Assert.Equal("Features/Literal/route.tsx", await GeneratorTestHarness.ExecuteTypeScript(client));
    }

    private const string Declarations = "public record LiteralProps(string Value); public record ParameterProps(string Value);";
    private const string HttpFixture = """
        public static class HttpFixture {
            public static string Request() => RequestAsync().GetAwaiter().GetResult();
            private static async System.Threading.Tasks.Task<string> RequestAsync() {
                var builder = WebApplication.CreateBuilder();
                builder.WebHost.UseSetting("urls", "http://127.0.0.1:0");
                await using var app = builder.Build();
                Fixture.Map(app);
                await app.StartAsync();
                try {
                    using var client = new System.Net.Http.HttpClient {
                        BaseAddress = new Uri(System.Linq.Enumerable.Single(app.Urls))
                    };
                    return await client.GetStringAsync("/users/new");
                }
                finally { await app.StopAsync(); }
            }
        }
        """;
}
