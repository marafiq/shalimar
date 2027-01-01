using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class MutationCancellationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationPropagatesAndNeverReplaysAfterSideEffects(bool cancelInHandler)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var executions = 0;
        async ValueTask Wait(CancellationToken token)
        {
            entered.TrySetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            catch (OperationCanceledException) { cancelled.TrySetResult(); throw; }
        }
        await using var server = await MutationProtocolTests.Start(app =>
            app.MapMutation<WriteRequest, WriteSuccess, WriteError>("slow", "/slow", async (input, http, token) =>
            {
                Assert.Equal(http.RequestAborted, token);
                Interlocked.Increment(ref executions);
                if (cancelInHandler) await Wait(token);
                return MutationResult<WriteSuccess, WriteError>.Success(new(input.Name));
            }), services =>
            {
                if (!cancelInHandler) services.AddScoped<IMutationValidator<WriteRequest>>(_ => new WaitingValidator(Wait));
            });
        var csrf = await MutationProtocolTests.Token(server.Client);
        using var cancellation = new CancellationTokenSource();
        using var message = MutationProtocolTests.Request(csrf, path: "/slow");
        var pending = server.Client.SendAsync(message, cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(cancelInHandler ? 1 : 0, executions);
    }

    private sealed class WaitingValidator(Func<CancellationToken, ValueTask> wait) : IMutationValidator<WriteRequest>
    {
        public async ValueTask<IReadOnlyList<MutationValidationError>> ValidateAsync(WriteRequest request, HttpContext http, CancellationToken token)
        {
            Assert.Equal(http.RequestAborted, token);
            await wait(token);
            return [];
        }
    }
}
