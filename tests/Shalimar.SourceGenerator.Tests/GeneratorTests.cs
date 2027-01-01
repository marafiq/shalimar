using System.Text.RegularExpressions;
using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class GeneratorTests
{
    [Fact]
    public async Task VirtualRoutesUseSharedBootstrapAndFeatureOwnedViews()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Message);",
            "app.MapGet(\"/example\", () => \"ok\").WithJsxFile(\"Features/Example/route.tsx\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        var routes = result.TypeScript["shalimar-routes.g.ts"].Replace(
            "import { rootRoute, index, route } from '@tanstack/virtual-file-routes'",
            "const rootRoute = (root, children) => ({root, children}); const index = file => ({file}); const route = (path, file) => ({path, file});");
        Assert.Equal("Shared/root.tsx|example|Features/Example/route.tsx",
            await GeneratorTestHarness.ExecuteTypeScript(routes +
                "\nconsole.log([routes.root, routes.children[0].path, routes.children[0].file].join('|'))"));
    }

    [Fact]
    public void DiscoversActualEndpointAndCompilesGeneratedCSharp()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Message);",
            "app.MapGet(\"/orders/{id:int}\", () => \"ok\").AsComponent<RootProps>();"));
        result.AssertSuccess();
        Assert.Contains("orders", result.TypeScript["shalimar-paths.g.ts"]);
        Assert.Contains("id", result.TypeScript["shalimar-paths.g.ts"]);
        Assert.Contains("$id", result.TypeScript["shalimar-routes.g.ts"]);
    }

    [Fact]
    public void UnrelatedMethodWithSameNameDoesNotCreateContract()
    {
        var result = GeneratorTestHarness.Run("""
            public class OrdinaryBuilder {
                public OrdinaryBuilder AsComponent<T>() => this;
            }
            public class Unsupported { public object Value { get; set; } = new(); }
            public static class Example { public static void Run() => new OrdinaryBuilder().AsComponent<Unsupported>(); }
            """);
        result.AssertSuccess();
        Assert.DoesNotContain("Unsupported", string.Join("\n", result.Generated.Values));
    }

    [Theory]
    [InlineData("object")]
    [InlineData("dynamic")]
    [InlineData("System.Action")]
    [InlineData("System.Type")]
    [InlineData("int[,]")]
    public void UnsupportedTypesFailWithoutPartialContracts(string type)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            $"public record RootProps({type} Value);"));
        result.AssertRejected();
    }

    [Fact]
    public void UnresolvedRouteFailsInsteadOfBecomingHomeRoute()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Message);",
            "var path = Environment.GetEnvironmentVariable(\"ROUTE\") ?? \"/orders\"; app.MapGet(path, () => \"ok\").AsComponent<RootProps>();"));
        result.AssertRejected();
    }

    [Fact]
    public void DuplicateRoutesFailWithoutPublishingPartialOutput()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Message); public record OtherProps(int Count);",
            "app.MapGet(\"/orders\", () => \"ok\").AsComponent<RootProps>(); app.MapGet(\"/orders\", () => \"ok\").AsComponent<OtherProps>();"));
        result.AssertRejected();
    }

    [Fact]
    public void TypeFailureSuppressesOtherwiseValidRouteOutput()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Message); public record BadProps(object Value);",
            "app.MapGet(\"/good\", () => \"ok\").AsComponent<RootProps>(); app.MapGet(\"/bad\", () => \"ok\").AsComponent<BadProps>();"));
        result.AssertRejected();
    }

    [Fact]
    public void SameInputProducesIdenticalContractArtifacts()
    {
        var source = GeneratorTestHarness.Source("public record RootProps(string Message, List<Child> Children); public record Child(Guid Id);");
        var first = GeneratorTestHarness.Run(source);
        var second = GeneratorTestHarness.Run(source);
        first.AssertSuccess();
        second.AssertSuccess();
        Assert.Equal(first.Generated.OrderBy(p => p.Key), second.Generated.OrderBy(p => p.Key));
    }

    [Fact]
    public async Task ComplexRecursiveGenericGraphCompilesInTypeScript()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record RootProps(Page<Node> Page, Dictionary<string, Node?> Lookup, byte[] Bytes,
                DateTimeOffset At, Guid Id, State State, IReadOnlyList<string?> Labels);
            public record Page<T>(IReadOnlyList<T> Items, int Total);
            public record Node(string Name, Node? Parent, List<Node> Children);
            public enum State { New, Ready }
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.DoesNotMatch(@"\bany\b", ts);
        Assert.Contains("null", ts);
        await GeneratorTestHarness.CheckTypeScript(ts);
    }

    [Fact]
    public async Task ActualSystemTextJsonOutputSatisfiesGeneratedContract()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public class BaseProps { public string Inherited { get; set; } = "base"; }
            public class RootProps : BaseProps {
                [JsonPropertyName("display-name")] public string Name { get; set; } = "Ada";
                [JsonIgnore] public object Secret { get; set; } = new();
                public string? Missing { get; set; }
                public Guid Id { get; set; } = Guid.Empty;
                public DateOnly Date { get; set; } = new(2026, 1, 1);
                public byte[] Payload { get; set; } = new byte[] { 1, 2, 3 };
                public List<Child> Children { get; set; } = new() { new Child(7, "item") };
            }
            public record Child(int Count, string Label);
            public static class JsonFixture {
                public static string Serialize() => JsonSerializer.Serialize(new RootProps(),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("display-name", ts);
        Assert.DoesNotContain("secret", ts, StringComparison.OrdinalIgnoreCase);
        var rootName = Regex.Match(ts, @"export\s+(?:interface|type)\s+(\w*RootProps\w*)").Groups[1].Value;
        Assert.NotEmpty(rootName);
        var json = GeneratorTestHarness.ExecuteJson(result, "JsonFixture", "Serialize");
        await GeneratorTestHarness.CheckTypeScript(ts + $"\nconst actual = {json} satisfies {rootName};\n" +
            $"// @ts-expect-error a missing required contract member must be rejected\nconst invalid: {rootName} = {{}};\n");
    }

    [Fact]
    public async Task NamespacedContractsAndHostileJsonNamesRemainDistinctAndCompilable()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record RootProps(First.Item First, Second.Item Second,
                [property: JsonPropertyName("*/\"\\\nEND_SHALIMAR_TS")] string Value);
            namespace First { public record Item(string Name); }
            namespace Second { public record Item(int Count); }
            """));
        result.AssertSuccess();
        var ts = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("T_First_002eItem", ts);
        Assert.Contains("T_Second_002eItem", ts);
        await GeneratorTestHarness.CheckTypeScript(ts);
    }

    [Fact]
    public void DuplicateSerializedPropertyNamesAreRejected()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("""
            public record RootProps(string Name, [property: JsonPropertyName("name")] int Other);
            """));
        result.AssertRejected();
    }
}
