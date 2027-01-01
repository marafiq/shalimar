using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public class ContextContractTests
{
    private static string Source(string declarations, string registrations = "services.AddShalimar<PageContext>();") =>
        "using Microsoft.Extensions.DependencyInjection;\n" + GeneratorTestHarness.Source(
            "public record RootProps(string Message);\n" + declarations + $$"""
            public static class Registration {
                public static void Configure(IServiceCollection services) { {{registrations}} }
            }
            """);

    [Fact]
    public async Task ContextUsesTheCompleteWireGraphAndStableAlias()
    {
        var result = GeneratorTestHarness.Run(Source("""
            public record PageContext(User? User, Dictionary<string, Box<User>> Teams);
            public record User([property: JsonPropertyName("display-name")] string Name, Guid Id);
            public record Box<T>(List<T> Members);
            """));
        result.AssertSuccess();
        var types = result.TypeScript["shalimar-types.g.ts"];
        Assert.Contains("export type ApplicationContext = ", types);
        await GeneratorTestHarness.CheckTypeScript(types + """

            const context: ApplicationContext = {
                user: null,
                teams: { engineering: { members: [{ 'display-name': 'Ada', id: 'id' }] } }
            };
            const name: string | undefined = context.user?.['display-name'];
            // @ts-expect-error Context must follow the declared wire graph.
            const invalid: ApplicationContext = { user: 3, teams: {} };
            """);
    }

    [Theory]
    [InlineData("services.AddShalimar<PageContext>(); services.AddShalimar<PageContext>();")]
    [InlineData("ShalimarExtensions.AddShalimar<PageContext>(services);")]
    [InlineData("Shalimar.ShalimarExtensions.AddShalimar<PageContext>(services);")]
    public void EquivalentRegistrationsHaveOneContext(string registrations)
    {
        var result = GeneratorTestHarness.Run(Source("public record PageContext(string Name);", registrations));
        result.AssertSuccess();
        Assert.DoesNotContain("ApplicationContext = never", result.TypeScript["shalimar-types.g.ts"]);
    }

    [Fact]
    public void DifferentContextTypesRejectAllArtifacts()
    {
        var result = GeneratorTestHarness.Run(Source("public record PageContext(string Name); public record OtherContext(int Id);",
            "services.AddShalimar<PageContext>(); services.AddShalimar<OtherContext>();"));
        result.AssertRejected();
        Assert.Contains(result.Diagnostics, d => d.Id == "SHALIMAR104" && d.GetMessage().Contains("one Shalimar context type"));
    }

    [Fact]
    public void UnsupportedContextGraphRejectsAllArtifacts()
    {
        var result = GeneratorTestHarness.Run(Source("public record PageContext(object Unknown);"));
        result.AssertRejected();
        Assert.Contains(result.Diagnostics, d => d.Id == "SHALIMAR103");
    }

    [Fact]
    public void MissingRegistrationDoesNotInventAContext()
    {
        var result = GeneratorTestHarness.Run(GeneratorTestHarness.Source("public record RootProps(string Message);"));
        result.AssertSuccess();
        Assert.Contains("export type ApplicationContext = never;", result.TypeScript["shalimar-types.g.ts"]);
    }

    [Fact]
    public void UnrelatedMethodNamedAddShalimarIsIgnored()
    {
        var result = GeneratorTestHarness.Run(Source("""
            public record PageContext(object Unsupported);
            public static class Unrelated { public static void AddShalimar<T>() { } }
            """, "Unrelated.AddShalimar<PageContext>();"));
        result.AssertSuccess();
        Assert.Contains("export type ApplicationContext = never;", result.TypeScript["shalimar-types.g.ts"]);
    }
}
