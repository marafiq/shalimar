using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class PageCancellationTests
{
    [Fact]
    public async Task CancellationDuringSerializationPublishesNoResponseBytes()
    {
        await using var fixture = await PageServer.Start();
        using var scope = fixture.App.Services.CreateScope();
        using var cancellation = new CancellationTokenSource();
        var http = Context<CancelProps>(scope.ServiceProvider, cancellation.Token);
        using var body = new MemoryStream();
        http.Response.Body = body;
        var result = await http.RenderComponent(new AppContext("test"), new CancelProps(cancellation.Cancel));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result.ExecuteAsync(http));
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal(0, body.Length);
        using var after = await PageProtocolTests.SendPage(fixture.Client, "/page");
        Assert.True(after.IsSuccessStatusCode);
    }

    [Fact]
    public async Task ResponseWriteReceivesRequestCancellationToken()
    {
        await using var fixture = await PageServer.Start();
        using var scope = fixture.App.Services.CreateScope();
        using var cancellation = new CancellationTokenSource();
        var http = Context<PageProps>(scope.ServiceProvider, cancellation.Token);
        using var body = new CancellingStream(cancellation);
        http.Response.Body = body;
        var result = await http.RenderComponent(new AppContext("test"), new PageProps("test"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result.ExecuteAsync(http));
        Assert.Equal(cancellation.Token, body.ObservedToken);
    }

    [Fact]
    public async Task ExplicitContextMustExactlyMatchConfiguredNonNullType()
    {
        await using var fixture = await PageServer.Start();
        using var scope = fixture.App.Services.CreateScope();
        var http = Context<PageProps>(scope.ServiceProvider, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(() => http.RenderComponent(new OtherContext("wrong"), new PageProps("test")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => http.RenderComponent<AppContext, PageProps>(null!, new PageProps("test")));
    }

    private static DefaultHttpContext Context<TProps>(IServiceProvider services, CancellationToken token)
    {
        var http = new DefaultHttpContext { RequestServices = services, RequestAborted = token };
        http.Request.Method = "GET";
        http.Request.Path = "/test";
        http.Request.Headers.Accept = ShalimarProtocol.MediaType;
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new ShalimarComponentMetadata(typeof(TProps))), "test"));
        return http;
    }

    public sealed class CancelProps(Action cancel)
    {
        public string Message { get { cancel(); return "cancelled"; } }
    }
    private sealed record OtherContext(string Source);

    private sealed class CancellingStream(CancellationTokenSource cancellation) : Stream
    {
        public CancellationToken ObservedToken { get; private set; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => 0;
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            ObservedToken = cancellationToken;
            cancellation.Cancel();
            return ValueTask.FromCanceled(cancellationToken);
        }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
