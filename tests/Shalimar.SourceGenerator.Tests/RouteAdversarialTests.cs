using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class RouteAdversarialTests
{
    [Theory]
    [InlineData("/text/{value}", "{value: \"!'()*\"}", "\"!'()*\"", "/text/%21%27%28%29%2A")]
    [InlineData("/text/{__shalimarSegments}", "{__shalimarSegments: 'hello'}", "\"hello\"", "/text/hello")]
    [InlineData("/text/{__shalimarPart}", "{__shalimarPart: 'hello'}", "\"hello\"", "/text/hello")]
    [InlineData("/text/{value}/", "{value: 'hello'}", "\"hello\"", "/text/hello/")]
    [InlineData("/amount/{value:decimal}", "{value: '79228162514264337593543950335'}", "decimal.MaxValue", "/amount/79228162514264337593543950335")]
    [InlineData("/enabled/{value:bool}", "{value: true}", "true", "/enabled/true")]
    public async Task HelpersPreserveEncodingPrecisionAndCallerIdentifiers(string route, string tsArgs, string csArgs, string expected)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Value); public static class FixtureHelper { public static string Get() => Shalimar.Generated.Routes.RootProps(" + csArgs + "); }",
            "app.MapGet(\"" + route + "\", () => \"ok\").AsComponent<RootProps>();"), allowGeneratedReferences: true);
        result.AssertSuccess();
        var paths = result.TypeScript["shalimar-paths.g.ts"];
        await GeneratorTestHarness.CheckTypeScript(paths);
        Assert.Equal(expected, GeneratorTestHarness.ExecuteJson(result, "FixtureHelper", "Get"));
        Assert.Equal(expected, await GeneratorTestHarness.ExecuteTypeScript(paths + "\nconsole.log(paths.rootProps(" + tsArgs + "));"));
    }

    [Theory]
    [InlineData("int", "2147483648")]
    [InlineData("int", "1.5")]
    [InlineData("long", "9223372036854775808n")]
    [InlineData("double", "Infinity")]
    [InlineData("float", "3.5e38")]
    [InlineData("decimal", "'79228162514264337593543950336'")]
    [InlineData("decimal", "'0.00000000000000000000000000001'")]
    [InlineData("alpha", "'abc\\n'")]
    [InlineData("guid", "'00000000-0000-0000-0000-000000000000\\n'")]
    public async Task TypeScriptHelpersRejectOutOfContractValues(string constraint, string value)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);",
            "app.MapGet(\"/values/{value:" + constraint + "}\", () => \"ok\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        var script = result.TypeScript["shalimar-paths.g.ts"] + "\ntry { paths.rootProps({value: " + value + "}); console.log('accepted'); } catch { console.log('rejected'); }";
        Assert.Equal("rejected", await GeneratorTestHarness.ExecuteTypeScript(script));
    }

    [Theory]
    [InlineData("/files/{value}", "'..'")]
    [InlineData("/files/{**value}", "'a/../b'")]
    [InlineData("/files/{*value}", "'a/./b'")]
    public async Task HelpersRejectPathNormalization(string route, string value)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);",
            "app.MapGet(\"" + route + "\", () => \"ok\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        Assert.Equal("rejected", await GeneratorTestHarness.ExecuteTypeScript(result.TypeScript["shalimar-paths.g.ts"] +
            "\ntry { paths.rootProps({value: " + value + "}); console.log('accepted'); } catch { console.log('rejected'); }"));
    }

    [Theory]
    [InlineData("app.MapGet(\"/x\", () => \"ok\").WithJsxFile(\"Features/Custom/route.tsx\").AsComponent<RootProps>();")]
    [InlineData("app.MapGet(\"/x\", () => \"ok\").AsComponent<RootProps>().WithJsxFile(\"Features/Custom/route.tsx\");")]
    public async Task ExplicitComponentPathWorksOnEitherSideOfMarker(string endpoint)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);", endpoint));
        result.AssertSuccess();
        var routes = result.TypeScript["shalimar-routes.g.ts"].Replace("import { rootRoute, index, route } from '@tanstack/virtual-file-routes'", "const rootRoute = (_root, children) => children; const index = file => file; const route = (_path, file) => file;");
        Assert.Equal("Features/Custom/route.tsx", await GeneratorTestHarness.ExecuteTypeScript(routes + "\nconsole.log(routes[0]);"));
    }

    [Fact]
    public void ReassignedGroupIsRejected()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);",
            "var group = app.MapGroup(\"/a\"); group = app.MapGroup(\"/b\"); group.MapGet(\"/x\", () => \"ok\").AsComponent<RootProps>();"));
        result.AssertRejected();
    }

    [Fact]
    public async Task NestedGroupsAndNamedArgumentsResolveSemantically()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);",
            "const string prefix = \"/v1\"; var group = app.MapGroup(prefix).MapGroup(prefix: \"/sales\"); group.MapGet(handler: () => \"ok\", pattern: \"/orders/{id:int}\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        Assert.Equal("/v1/sales/orders/9", await GeneratorTestHarness.ExecuteTypeScript(result.TypeScript["shalimar-paths.g.ts"] + "\nconsole.log(paths.rootProps({id:9}));"));
    }
    [Theory]
    [InlineData("if (DateTime.UtcNow.Day == 1) app.MapGet(\"/x\", () => \"ok\").AsComponent<RootProps>();")]
    [InlineData("for (var i = 0; i < 2; i++) app.MapGet(\"/x\", () => \"ok\").AsComponent<RootProps>();")]
    [InlineData("var endpoint = app.MapGet(\"/x\", () => \"ok\"); endpoint.WithJsxFile(\"Features/Custom/route.tsx\"); endpoint.AsComponent<RootProps>();")]
    [InlineData("var group = app.MapGroup(\"/api\"); group.WithMetadata(\"detached\"); group.MapGet(\"/x\", () => \"ok\").AsComponent<RootProps>();")]
    public void DynamicRegistrationAndDetachedConventionsAreRejected(string endpoint)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);", endpoint));
        result.AssertRejected();
    }

    [Fact]
    public async Task LocalEndpointWithMetadataInMarkerChainIsSupported()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);",
            "var endpoint = app.MapGet(\"/x\", () => \"ok\"); endpoint.AsComponent<RootProps>().WithJsxFile(\"Features/Custom/route.tsx\");"));
        result.AssertSuccess();
        var routes = result.TypeScript["shalimar-routes.g.ts"].Replace("import { rootRoute, index, route } from '@tanstack/virtual-file-routes'", "const rootRoute = (_root, children) => children; const index = file => file; const route = (_path, file) => file;");
        Assert.Equal("Features/Custom/route.tsx", await GeneratorTestHarness.ExecuteTypeScript(routes + "\nconsole.log(routes[0]);"));
    }

    [Fact]
    public async Task PrototypeNamedComponentIsAnOwnCallableHelper()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record __proto__(string Value);",
            "app.MapGet(\"/prototype\", () => \"ok\").AsComponent<__proto__>();"));
        result.AssertSuccess();
        var paths = result.TypeScript["shalimar-paths.g.ts"];
        await GeneratorTestHarness.CheckTypeScript(paths + "\npaths.__proto__();");
        Assert.Equal("/prototype", await GeneratorTestHarness.ExecuteTypeScript(paths + "\nif (!Object.hasOwn(paths, '__proto__')) throw new Error('missing own helper'); console.log(paths.__proto__());"));
    }

    [Theory]
    [InlineData("constructor")]
    [InlineData("toString")]
    [InlineData("__proto__")]
    public async Task OptionalPrototypeNamedParameterDefaultsToAbsent(string parameter)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Value);",
            "app.MapGet(\"/optional/{" + parameter + "?}\", () => \"ok\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        var paths = result.TypeScript["shalimar-paths.g.ts"];
        await GeneratorTestHarness.CheckTypeScript(paths);
        Assert.Equal("/optional", await GeneratorTestHarness.ExecuteTypeScript(paths + "\nconsole.log(paths.rootProps());"));
    }

}
