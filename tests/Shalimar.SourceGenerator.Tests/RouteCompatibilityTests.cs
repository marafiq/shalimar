using System.Reflection;
using System.Text.Json;
using Xunit;
namespace Shalimar.SourceGenerator.Tests;

public class RouteCompatibilityTests
{
    // First two fixtures reproduce the independent judge's routing counterexamples.
    [Theory]
    [InlineData("/v/{value:int}", "/v/{**other}")]
    [InlineData("/v/{value?}", "/v/{other}")]
    [InlineData("/v/{value:int=1}", "/v/{other}")]
    [InlineData("/v/{value?}", "/v")]
    [InlineData("/v/{**other}", "/v")]
    [InlineData("/{**all}", "/a/b/c")]
    [InlineData("/v/{value:int}", "/v/{other:alpha}")]
    [InlineData("/v/{value}/tail", "/v/static/{other}")]
    [InlineData("/V/{value?}", "/v/{**other}")]
    [InlineData("/v/{value?}/", "/v/")]
    public void UnprovenOverlappingLanguagesAreRejectedAtomically(string first, string second)
    {
        foreach (var (a, b) in new[] { (first, second), (second, first) })
        {
            var result = Pair(a, b);
            result.AssertRejected();
            Assert.Contains(result.Diagnostics, d => d.Id == "SHALIMAR102" && d.GetMessage().Contains("overlapping"));
        }
    }

    [Theory]
    [InlineData("/a/{id:int}", "/b/{**path}")]
    [InlineData("/a/{id?}", "/b/{value}")]
    [InlineData("/a/{id:int}/x", "/a/{value}/y")]
    [InlineData("/a/{id?}", "/a/{value}/tail")]
    [InlineData("/", "/a/{id:int}")]
    [InlineData("/a", "/a/b/{**path}")]
    [InlineData("/a/{**path}", "/b/{**other}")]
    [InlineData("/a/{id:int}", "/a/{value}/details")]
    [InlineData("/users/new", "/users/{id}")]
    [InlineData("/users/new", "/users/{id?}")]
    [InlineData("/users/new", "/users/{**other}")]
    [InlineData("/users/{id}", "/users/{**other}")]
    public void DisjointOrVerifiedPrecedenceLanguagesRemainSupported(string first, string second)
    {
        Pair(first, second).AssertSuccess();
        Pair(second, first).AssertSuccess();
    }

    private static GeneratorResult Pair(string first, string second) => GeneratorTestHarness.Run(GeneratorTestHarness.Source(
        "public record RootProps(string Value); public record OtherProps(string Value);",
        "app.MapGet(" + JsonSerializer.Serialize(first) + ", () => \"first\").AsComponent<RootProps>();" +
        "app.MapGet(" + JsonSerializer.Serialize(second) + ", () => \"second\").AsComponent<OtherProps>();"));

    [Theory]
    [InlineData("/example.org")]
    [InlineData("//example.org")]
    [InlineData("/")]
    public async Task CatchAllCannotProduceNetworkPathReference(string value)
    {
        var result = CatchAll();
        var exception = Assert.Throws<TargetInvocationException>(() => GeneratorTestHarness.ExecuteJson(result, "HelperFixture", "Get", value));
        Assert.IsType<ArgumentException>(exception.InnerException);
        var script = result.TypeScript["shalimar-paths.g.ts"] + "\ntry { const path = paths.rootProps({value: " + JsonSerializer.Serialize(value) + "}); console.log(new URL(path, 'https://application.test').origin); } catch { console.log('rejected'); }";
        Assert.Equal("rejected", await GeneratorTestHarness.ExecuteTypeScript(script));
    }

    [Theory]
    [InlineData("example.org/path")]
    [InlineData("a b/c")]
    [InlineData("%2fexample.org")]
    [InlineData("\\example.org")]
    public async Task CatchAllPathsResolveToApplicationOrigin(string value)
    {
        var result = CatchAll();
        var serverPath = GeneratorTestHarness.ExecuteJson(result, "HelperFixture", "Get", value);
        Assert.Equal("application.test", new Uri(new Uri("https://application.test"), serverPath).Host);
        var script = result.TypeScript["shalimar-paths.g.ts"] + "\nconst path = paths.rootProps({value: " + JsonSerializer.Serialize(value) + "}); console.log(JSON.stringify([path, new URL(path, 'https://application.test').origin]));";
        var actual = JsonSerializer.Deserialize<string[]>(await GeneratorTestHarness.ExecuteTypeScript(script))!;
        Assert.Equal(serverPath, actual[0]);
        Assert.Equal("https://application.test", actual[1]);
    }

    private static GeneratorResult CatchAll()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Value); public static class HelperFixture { public static string Get(string value) => Shalimar.Generated.Routes.RootProps(value); }",
            "app.MapGet(\"/{**value}\", () => \"ok\").AsComponent<RootProps>();"), allowGeneratedReferences: true);
        result.AssertSuccess();
        return result;
    }
}
