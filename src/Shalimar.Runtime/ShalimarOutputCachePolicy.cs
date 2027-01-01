using Microsoft.AspNetCore.OutputCaching;

namespace Shalimar;

/// <summary>Final component endpoint policy: personalized pages are never output-cache entries.</summary>
internal sealed class ShalimarOutputCachePolicy : IOutputCachePolicy
{
    internal static readonly ShalimarOutputCachePolicy Instance = new();
    private ShalimarOutputCachePolicy() { }
    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellationToken) => Disable(context, cancellationToken);
    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellationToken) => Disable(context, cancellationToken);
    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellationToken) => Disable(context, cancellationToken);
    private static ValueTask Disable(OutputCacheContext context, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        context.EnableOutputCaching = false;
        context.AllowCacheLookup = false;
        context.AllowCacheStorage = false;
        return ValueTask.CompletedTask;
    }
}
