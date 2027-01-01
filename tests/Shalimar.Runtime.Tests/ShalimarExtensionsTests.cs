using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class ShalimarExtensionsTests
{
    [Fact]
    public void AddShalimar_RegistersOptions()
    {
        var services = new ServiceCollection();

        services.AddShalimar<TestContext>(options =>
        {
            options.ContextFactory = (sp, http) => new TestContext { Value = "test" };
        });

        var provider = services.BuildServiceProvider();
        var options = provider.GetService<ShalimarOptions<TestContext>>();

        Assert.NotNull(options);
        Assert.NotNull(options.ContextFactory);
    }

    [Fact]
    public void AddShalimar_RegistersShellRenderer()
    {
        // This test can only verify that the service is registered
        // Actually resolving ShellRenderer requires IWebHostEnvironment
        var services = new ServiceCollection();

        services.AddShalimar<TestContext>();

        var provider = services.BuildServiceProvider();
        var descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(ShellRenderer));

        Assert.NotNull(descriptor);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddShalimar_WorksWithoutConfigure()
    {
        var services = new ServiceCollection();

        services.AddShalimar<TestContext>();

        var provider = services.BuildServiceProvider();
        var options = provider.GetService<ShalimarOptions<TestContext>>();

        Assert.NotNull(options);
        Assert.Null(options.ContextFactory); // Should be null when not configured
    }

    [Fact]
    public async Task RenderComponentRejectsAPropsTypeDifferentFromEndpointContract()
    {
        var http = new DefaultHttpContext();
        http.SetEndpoint(new Endpoint(null,
            new EndpointMetadataCollection(new ShalimarComponentMetadata(typeof(TestContext))), "test"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            http.RenderComponent(new TestContext(), new { Value = "different anonymous contract" }));
        Assert.Contains("exact declared props type", error.Message);
    }

    [Fact]
    public async Task RenderComponentRejectsNullForNonNullableRootContract()
    {
        var http = new DefaultHttpContext();
        http.SetEndpoint(new Endpoint(null,
            new EndpointMetadataCollection(new ShalimarComponentMetadata(typeof(TestContext))), "test"));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            http.RenderComponent<TestContext, TestContext>(new TestContext(), null!));
        Assert.Contains("cannot be null", error.Message);
    }

    private record TestContext
    {
        public string Value { get; init; } = "";
    }
}
