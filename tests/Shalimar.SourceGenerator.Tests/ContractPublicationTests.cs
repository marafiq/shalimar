using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public sealed class ContractPublicationTests
{
    [Theory]
    [InlineData("Routes")]
    [InlineData("GetType")]
    [InlineData("ToString")]
    public void ReservedHelperNamesFailBeforeEmittingInvalidCSharp(string name)
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            $"public class {name} {{ public string Message {{ get; set; }} = string.Empty; }}",
            $"app.MapGet(\"/\", () => \"ok\").AsComponent<{name}>();"));
        result.AssertRejected();
    }

    [Fact]
    public void CaseFoldedHelperCollisionsFailBeforeEmittingDuplicateTypeScriptKeys()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record ItemProps(string Value); public record itemProps(string Value);",
            "app.MapGet(\"/a\", () => \"ok\").AsComponent<ItemProps>(); app.MapGet(\"/b\", () => \"ok\").AsComponent<itemProps>();"));
        result.AssertRejected();
    }

    [Fact]
    public void ParameterNamesDoNotDisguiseConflictingClientRoutes()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Value); public record OtherProps(string Value);",
            "app.MapGet(\"/a/{id:int}\", () => \"ok\").AsComponent<RootProps>(); app.MapGet(\"/a/{name:alpha}\", () => \"ok\").AsComponent<OtherProps>();"));
        result.AssertRejected();
    }

    [Fact]
    public void StaticComponentDeclarationIsNotSilentlyIgnored()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source(
            "public record RootProps(string Value);",
            "Shalimar.RouteBuilderExtensions.AsComponent<RootProps>(app.MapGet(\"/\", () => \"ok\"));"));
        result.AssertRejected();
    }

    [Fact]
    public async Task StablePropsMapCarriesTheEntireGeneratedType()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(List<Child> Children); public record Child(string Name);"));
        result.AssertSuccess();
        await GeneratorTestHarness.CheckTypeScript(result.TypeScript["shalimar-types.g.ts"] + """

            const good: ComponentProps['rootProps'] = { children: [{ name: 'nested' }] };
            // @ts-expect-error child contract must remain enforced through the public props map
            const bad: ComponentProps['rootProps'] = { children: [{ name: 123 }] };
            """);
    }
}
