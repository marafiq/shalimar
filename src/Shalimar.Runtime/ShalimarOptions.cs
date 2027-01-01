using Microsoft.AspNetCore.Http;

namespace Shalimar;

public class ShalimarOptions<TContext> where TContext : class
{
    /// <summary>Creates the application context after routing and authorization.</summary>
    public Func<IServiceProvider, HttpContext, TContext>? ContextFactory { get; set; }

    /// <summary>Asynchronous alternative to ContextFactory; receives RequestAborted.</summary>
    public Func<IServiceProvider, HttpContext, CancellationToken, ValueTask<TContext>>? ContextFactoryAsync { get; set; }

    /// <summary>Optional deployment identity. Default: application build and asset-manifest fingerprint.</summary>
    public string? AssetVersion { get; set; }
}

internal interface IShalimarApplication
{
    Type ContextType { get; }
    string? AssetVersion { get; }
    Task<IResult> CreatePageAsync<TProps>(HttpContext http, TProps props, string title);
}

internal sealed class ShalimarApplication<TContext>(ShalimarOptions<TContext> options) : IShalimarApplication where TContext : class
{
    private readonly Func<IServiceProvider, HttpContext, TContext>? _factory = options.ContextFactory;
    private readonly Func<IServiceProvider, HttpContext, CancellationToken, ValueTask<TContext>>? _asyncFactory = options.ContextFactoryAsync;
    public Type ContextType => typeof(TContext);
    public string? AssetVersion { get; } = options.AssetVersion;

    public async Task<IResult> CreatePageAsync<TProps>(HttpContext http, TProps props, string title)
    {
        http.RequestAborted.ThrowIfCancellationRequested();
        var context = _asyncFactory != null
            ? await _asyncFactory(http.RequestServices, http, http.RequestAborted)
            : _factory?.Invoke(http.RequestServices, http);
        http.RequestAborted.ThrowIfCancellationRequested();
        if (context == null) throw new InvalidOperationException("Shalimar: Configure a context factory returning a non-null value before using RenderPage(props, title).");
        return new ShalimarPageResult<TContext, TProps>(context, props, title);
    }
}
