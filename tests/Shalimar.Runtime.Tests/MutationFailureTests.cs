using System.Net;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class MutationFailureTests
{
    [Fact]
    public async Task SerializationFailureAfterHandlerDoesNotWriteSuccessOrReplayHandler()
    {
        var calls = 0;
        await using var server = await MutationProtocolTests.Start(app =>
            app.MapMutation<WriteRequest, FragileSuccess, WriteError>("serialization", "/serialization", (input, http, ct) =>
            {
                Interlocked.Increment(ref calls);
                return ValueTask.FromResult(MutationResult<FragileSuccess, WriteError>.Success(new()));
            }));
        using var request = MutationProtocolTests.Request(await MutationProtocolTests.Token(server.Client), path: "/serialization");
        using var response = await server.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("sanitized-by-application", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task GatePrecedesGroupFilters()
    {
        var calls = 0;
        await using var server = await MutationProtocolTests.Start(app =>
        {
            var group = app.MapGroup("").AddEndpointFilter(async (context, next) => { Interlocked.Increment(ref calls); return await next(context); });
            group.MapMutation<WriteRequest, WriteSuccess, WriteError>("write", "/write", (input, http, ct) =>
            { Interlocked.Increment(ref calls); return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name))); });
        });
        using var request = MutationProtocolTests.Request(await MutationProtocolTests.Token(server.Client));
        request.Headers.Remove(ShalimarProtocol.VersionHeader);
        using var response = await server.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, calls);
    }
}

public sealed class FragileSuccess
{
    [JsonPropertyOrder(0)] public string Prefix => new('x', 65536);
    [JsonPropertyOrder(1)] public string Failure => throw new InvalidOperationException("never disclose this serialization error");
}
