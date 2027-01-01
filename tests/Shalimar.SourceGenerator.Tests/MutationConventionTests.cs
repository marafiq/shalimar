using Xunit;

namespace Shalimar.SourceGenerator.Tests;

public sealed class MutationConventionTests
{
    private const string Registration = "app.MapMutation<Request,Success,Failure>(\"save\",\"/save\",(input,http,token)=>System.Threading.Tasks.ValueTask.FromResult(MutationResult<Success,Failure>.Success(new Success(true))))";
    private static string Source(string endpoint, string declarations = "") => "using Microsoft.Extensions.DependencyInjection;\n" + MutationContractTests.Source("public record Request(string Name);\n" + declarations, endpoint);

    [Theory]
    [InlineData(".AddEndpointFilter((context,next)=>next(context))")]
    [InlineData(".AddEndpointFilterFactory((context,next)=>next)")]
    [InlineData(".CacheOutput()")]
    [InlineData(".AddEndpointFilter((context,next)=>next(context)).AddEndpointFilterFactory((context,next)=>next).CacheOutput().RequireAuthorization()")]
    public void RealFrameworkEndpointConventionsPreserveTypedMutationContracts(string convention)
    {
        var result = GeneratorTestHarness.Run(Source(Registration + convention + ";"));
        result.AssertSuccess();
        Assert.Contains("MutationCatalog.g.cs", result.Generated.Keys);
    }

    [Theory]
    [InlineData(".AddEndpointFilter((context,next)=>next(context))")]
    [InlineData(".AddEndpointFilterFactory((context,next)=>next)")]
    [InlineData(".CacheOutput()")]
    [InlineData(".AddEndpointFilter((context,next)=>next(context)).AddEndpointFilterFactory((context,next)=>next).CacheOutput()")]
    public void RealFrameworkGroupConventionsWorkInlineAndThroughRetainedGroups(string convention)
    {
        var inline = Registration.Replace("app.MapMutation", "app.MapGroup(\"/api\")" + convention + ".MapMutation");
        GeneratorTestHarness.Run(Source(inline + ";")).AssertSuccess();
        var retainedChain = "var group = app.MapGroup(\"/api\");" + Registration.Replace("app.MapMutation", "group" + convention + ".MapMutation") + ";";
        GeneratorTestHarness.Run(Source(retainedChain)).AssertSuccess();
        var retained = "var group = app.MapGroup(\"/api\")" + convention + ";" + Registration.Replace("app.MapMutation", "group.MapMutation") + ";";
        GeneratorTestHarness.Run(Source(retained)).AssertSuccess();
        var detached = "var group = app.MapGroup(\"/api\"); group" + convention + ";" + Registration.Replace("app.MapMutation", "group.MapMutation") + ";";
        GeneratorTestHarness.Run(Source(detached)).AssertSuccess();
    }

    [Theory]
    [InlineData(".AddEndpointFilter(42)", "Microsoft.AspNetCore.Http", "EndpointFilterExtensions", "AddEndpointFilter")]
    [InlineData(".AddEndpointFilterFactory(42)", "Microsoft.AspNetCore.Http", "EndpointFilterExtensions", "AddEndpointFilterFactory")]
    [InlineData(".CacheOutput(42)", "Microsoft.Extensions.DependencyInjection", "OutputCacheConventionBuilderExtensions", "CacheOutput")]
    public void NamespaceAndTypeLookalikesCannotImpersonateFrameworkConventions(string convention, string ns, string type, string method)
    {
        var declarations = $$"""
            namespace {{ns}} {
                public static class {{type}} {
                    public static T {{method}}<T>(this T builder,int fake) where T:Microsoft.AspNetCore.Builder.IEndpointConventionBuilder => builder;
                }
            }
            """;
        GeneratorTestHarness.Run(Source(Registration + convention + ";", declarations)).AssertRejected();
        GeneratorTestHarness.Run(Source("var group = app.MapGroup(\"/api\"); group" + convention + ";" + Registration.Replace("app.MapMutation", "group.MapMutation") + ";", declarations)).AssertRejected();
    }

    [Fact]
    public void DetachedGroupFiltersCannotHideArbitraryMetadata()
    {
        var source = "var group=app.MapGroup(\"/api\"); group.AddEndpointFilter((context,next)=>next(context)).WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));" + Registration.Replace("app.MapMutation", "group.MapMutation") + ";";
        GeneratorTestHarness.Run(Source(source)).AssertRejected();
    }

    [Fact]
    public void MutationGroupCacheDoesNotExpandTheExistingPageConventionProfile()
    {
        var source = "var group=app.MapGroup(\"/api\").AddEndpointFilter((context,next)=>next(context));" + Registration.Replace("app.MapMutation", "group.MapMutation") + ";group.MapGet(\"/page\",()=>\"ok\").AsComponent<RootProps>();";
        GeneratorTestHarness.Run(Source(source,"public record RootProps(string Name);")).AssertRejected();
    }
    [Fact]
    public void DetachedGroupFilterResultsCannotEscapeAsUncheckedAliases()
    {
        var source = "var group=app.MapGroup(\"/api\"); var alias=group.AddEndpointFilter((context,next)=>next(context)); alias.WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));" + Registration.Replace("app.MapMutation", "group.MapMutation") + ";";
        GeneratorTestHarness.Run(Source(source)).AssertRejected();
    }

    [Theory]
    [InlineData("(REGISTRATION).WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    [InlineData("(REGISTRATION.AddEndpointFilter((context,next)=>next(context))).WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    [InlineData("var alias=(REGISTRATION.AddEndpointFilter((context,next)=>next(context))); alias.WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    [InlineData("var alias=(Microsoft.AspNetCore.Builder.RouteHandlerBuilder)REGISTRATION; alias.WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    [InlineData("Microsoft.AspNetCore.Builder.RouteHandlerBuilder Build() => REGISTRATION;")]
    [InlineData("Microsoft.AspNetCore.Builder.RouteHandlerBuilder alias=null!; alias=REGISTRATION;")]
    [InlineData("Consume(REGISTRATION); void Consume(Microsoft.AspNetCore.Builder.RouteHandlerBuilder builder) => builder.WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    public void MutationBuilderResultsCannotEscapeConventionValidation(string statement)
    {
        GeneratorTestHarness.Run(Source(statement.Replace("REGISTRATION",Registration))).AssertRejected();
    }

    [Theory]
    [InlineData("(group.AddEndpointFilter((context,next)=>next(context))).WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    [InlineData("var alias=(group.AddEndpointFilter((context,next)=>next(context))); alias.WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    [InlineData("var alias=(Microsoft.AspNetCore.Routing.RouteGroupBuilder)group.CacheOutput(); alias.WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(new[]{\"GET\"}));")]
    public void GroupConventionResultsCannotEscapeThroughWrappers(string statement)
    {
        GeneratorTestHarness.Run(Source("var group=app.MapGroup(\"/api\");" + statement + Registration.Replace("app.MapMutation","group.MapMutation") + ";")).AssertRejected();
    }

    [Fact]
    public void ParenthesizedSupportedChainsAndDiscardedVoidBodiesRemainValid()
    {
        GeneratorTestHarness.Run(Source("(" + Registration + ").AddEndpointFilter((context,next)=>next(context));")).AssertSuccess();
        var source=Source("", "public static class OtherRegistration { public static void Map(WebApplication app) => " + Registration + "; }");
        GeneratorTestHarness.Run(source).AssertSuccess();
    }

}
