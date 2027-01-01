using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Shalimar;

public static class ShalimarExtensions
{
    public static IServiceCollection AddShalimar<TContext>(this IServiceCollection services,
        Action<ShalimarOptions<TContext>>? configure = null) where TContext : class
    {
        if (services.Any(service => service.ServiceType == typeof(IShalimarApplication)))
            throw new InvalidOperationException("Shalimar: Register exactly one application context with AddShalimar<TContext>.");
        var options = new ShalimarOptions<TContext>();
        configure?.Invoke(options);
        if (options.ContextFactory != null && options.ContextFactoryAsync != null)
            throw new InvalidOperationException("Shalimar: Configure either ContextFactory or ContextFactoryAsync, not both.");
        services.AddSingleton(options);
        services.AddSingleton<IShalimarApplication>(new ShalimarApplication<TContext>(options));
        services.AddSingleton<ShalimarAssets>();
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<ShalimarAssets>());
        services.AddSingleton<ShellRenderer>();
        return services;
    }

    /// <summary>
    /// Establishes routing and page cache headers. Call before explicit UseAuthentication,
    /// UseAuthorization and UseOutputCache so short-circuited responses are also protected.
    /// </summary>
    public static IApplicationBuilder UseShalimar(this IApplicationBuilder app)
    {
        app.UseRouting();
        app.Use(async (http, next) =>
        {
            var pageRequest = http.GetEndpoint()?.Metadata.GetMetadata<ShalimarComponentMetadata>() != null ||
                ShalimarProtocol.Negotiate(http.Request) != PageRepresentation.Html;
            if (pageRequest)
            {
                http.Response.OnStarting(() =>
                {
                    ShalimarProtocol.SetPrivateHeaders(http.Response);
                    return Task.CompletedTask;
                });
            }
            await next(http);
        });
        app.UseStaticFiles();
        return app;
    }

    public static Task<IResult> RenderComponent<TContext, TProps>(this HttpContext http,
        TContext context, TProps props, string title = "Shalimar App") where TContext : class
    {
        http.RequestAborted.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(title);
        ValidateProps(http, props);
        var application = http.RequestServices.GetRequiredService<IShalimarApplication>();
        if (typeof(TContext) != application.ContextType || context is null)
            throw new InvalidOperationException("Shalimar: Render the exact configured, non-null application context type.");
        return Task.FromResult<IResult>(new ShalimarPageResult<TContext, TProps>(context, props, title));
    }

    public static IResult RenderPage<TProps>(this HttpContext http, TProps props, string title = "Shalimar App")
    {
        http.RequestAborted.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(title);
        ValidateProps(http, props);
        _ = http.RequestServices.GetRequiredService<IShalimarApplication>();
        return new ShalimarFactoryPageResult<TProps>(props, title);
    }

    internal static ShalimarComponentMetadata ValidateProps<TProps>(HttpContext http, TProps props)
    {
        var contract = http.GetEndpoint()?.Metadata.GetMetadata<ShalimarComponentMetadata>()
            ?? throw new InvalidOperationException("Shalimar: RenderComponent requires an endpoint declared with AsComponent<TProps>().");
        if (contract.PropsType != typeof(TProps))
            throw new InvalidOperationException($"Shalimar: Endpoint declares props '{contract.PropsType}' but renders '{typeof(TProps)}'. Render the exact declared props type so the response matches the generated contract.");
        if (props is null) throw new InvalidOperationException("Shalimar: Component props cannot be null. Render a value matching the declared contract.");
        return contract;
    }
}
