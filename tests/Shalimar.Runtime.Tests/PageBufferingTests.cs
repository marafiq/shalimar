using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class PageBufferingTests
{
    private static readonly string[] Items = Enumerable.Range(0, 4096)
        .Select(i => $"{i}: </script> λ " + new string('x', 64)).ToArray();

    [Fact]
    public async Task LargeEnvelopeHasIdenticalHtmlAndJsonAndExactContentLength()
    {
        await using var fixture = await PageServer.Start();
        using var scope = fixture.App.Services.CreateScope();
        var props = new LargeProps(Items);
        using var jsonBytes = new MemoryStream();
        var jsonContext = Context<LargeProps>(scope.ServiceProvider, jsonBytes, json: true);
        await jsonContext.RenderPage(props).ExecuteAsync(jsonContext);
        Assert.Equal(jsonBytes.Length, jsonContext.Response.ContentLength);
        using var json = JsonDocument.Parse(jsonBytes.ToArray());
        using var htmlBytes = new MemoryStream();
        var htmlContext = Context<LargeProps>(scope.ServiceProvider, htmlBytes, json: false);
        await htmlContext.RenderPage(props).ExecuteAsync(htmlContext);
        var html = System.Text.Encoding.UTF8.GetString(htmlBytes.ToArray());
        Assert.True(JsonElement.DeepEquals(json.RootElement, ShellRendererTests.Bootstrap(html)));
        Assert.DoesNotContain("</script> λ", html);
        Assert.Equal(Items.Length, json.RootElement.GetProperty("props").GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task FailureAfterLargeSerializedPrefixWritesNothingAndLaterPagesRecover(bool json, bool cancel)
    {
        await using var fixture = await PageServer.Start();
        using var scope = fixture.App.Services.CreateScope();
        // Repeated failures exercise disposal after rented buffers have been filled.
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var cancellation = new CancellationTokenSource();
            using var body = new MemoryStream();
            var http = Context<FailingProps>(scope.ServiceProvider, body, json, cancellation.Token);
            var result = http.RenderPage(new FailingProps(() =>
            {
                if (cancel) cancellation.Cancel();
                else throw new InvalidOperationException("serialization failed");
            }));
            if (cancel) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result.ExecuteAsync(http));
            else await Assert.ThrowsAsync<InvalidOperationException>(() => result.ExecuteAsync(http));
            Assert.Equal(0, body.Length);
        }
        using var healthyBody = new MemoryStream();
        var healthy = Context<PageProps>(scope.ServiceProvider, healthyBody, json);
        await healthy.RenderPage(new PageProps("recovered")).ExecuteAsync(healthy);
        Assert.True(healthyBody.Length > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ResponseWriteFailureDoesNotRetainOrCorruptNextPage(bool json)
    {
        await using var fixture = await PageServer.Start();
        using var scope = fixture.App.Services.CreateScope();
        using var failedBody = new FailingWriteStream();
        var failed = Context<LargeProps>(scope.ServiceProvider, failedBody, json);
        await Assert.ThrowsAsync<IOException>(() => failed.RenderPage(new LargeProps(Items)).ExecuteAsync(failed));
        using var recoveredBody = new MemoryStream();
        var recovered = Context<PageProps>(scope.ServiceProvider, recoveredBody, json);
        await recovered.RenderPage(new PageProps("clean")).ExecuteAsync(recovered);
        var output = System.Text.Encoding.UTF8.GetString(recoveredBody.ToArray());
        using var document = json ? JsonDocument.Parse(output) : null;
        var page = document?.RootElement ?? ShellRendererTests.Bootstrap(output);
        Assert.Equal("clean", page.GetProperty("props").GetProperty("message").GetString());
    }

    private static DefaultHttpContext Context<TProps>(IServiceProvider services, Stream body, bool json, CancellationToken cancellationToken = default)
    {
        var http = new DefaultHttpContext { RequestServices = services, RequestAborted = cancellationToken };
        http.Request.Method = "GET";
        http.Request.Path = "/buffer-test";
        if (json) http.Request.Headers.Accept = ShalimarProtocol.MediaType;
        http.Response.Body = body;
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new ShalimarComponentMetadata(typeof(TProps))), "test"));
        return http;
    }

    public sealed record LargeProps(string[] Items);
    public sealed class FailingProps(Action fail)
    {
        [JsonPropertyOrder(0)] public string[] Prefix => Items;
        [JsonPropertyOrder(1)] public string Failure { get { fail(); return "cancelled"; } }
    }
    private sealed class FailingWriteStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromException(new IOException("write failed"));
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => Task.FromException(new IOException("write failed"));
    }
}
