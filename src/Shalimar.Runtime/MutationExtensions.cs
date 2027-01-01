using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Shalimar;

/// <summary>Typed writes through the ordinary ASP.NET endpoint authorization pipeline.</summary>
public static class MutationExtensions
{
    public static IServiceCollection AddShalimarMutations(this IServiceCollection services, Action<ShalimarMutationOptions>? configure = null)
    {
        services.AddAntiforgery(options => options.HeaderName = ShalimarMutationProtocol.AntiforgeryHeader);
        var options = services.AddOptions<ShalimarMutationOptions>()
            .Validate(value => value.MaximumBodyBytes > 0 && value.MaximumBodyBytes < int.MaxValue && value.MaximumJsonDepth is > 0 and <= 256, "Mutation resource limits are invalid.")
            .ValidateOnStart();
        if (configure != null) options.Configure(configure);
        services.TryAddSingleton<MutationRuntime>();
        return services;
    }

    /// <summary>Maps a no-store token GET endpoint. Mounting with UsePathBase applies normally.</summary>
    public static RouteHandlerBuilder MapShalimarMutationTokenEndpoint(this IEndpointRouteBuilder endpoints, string pattern = ShalimarMutationProtocol.TokenPath)
    {
        var builder = endpoints.MapGet(pattern, (HttpContext http) =>
        {
            http.RequestAborted.ThrowIfCancellationRequested();
            var tokens = http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http);
            var version = http.RequestServices.GetRequiredService<ShalimarAssets>().Snapshot.Version;
            return new MutationJsonResult<ShalimarMutationProtocol.TokenEnvelope>(200,
                new(tokens.RequestToken ?? throw new InvalidOperationException("Antiforgery did not issue a request token."), version));
        }).WithMetadata(new ShalimarMutationTokenMetadata());
        builder.Finally(endpoint => endpoint.Metadata.Add(ShalimarOutputCachePolicy.Instance));
        return builder;
    }

    /// <summary>
    /// Maps a typed POST. Generated structural validation, deployment and CSRF checks run
    /// before application endpoint filters and the handler. Apply RequireAuthorization as
    /// appropriate; authentication and authorization remain ASP.NET middleware concerns.
    /// </summary>
    /// <remarks>
    /// Cancellation does not roll back side effects; callers must never automatically replay
    /// an interrupted request. Filters must return the original next result and may not invoke
    /// next twice or substitute a success. The handler receives RequestAborted.
    /// </remarks>
    public static RouteHandlerBuilder MapMutation<TRequest, TSuccess, TError>(this IEndpointRouteBuilder endpoints,
        string operationName, string pattern,
        Func<TRequest, HttpContext, CancellationToken, ValueTask<MutationResult<TSuccess, TError>>> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);
        ArgumentNullException.ThrowIfNull(handler);
        var key = new object();
        async Task<IResult> Invoke(HttpContext http)
        {
            var state = http.Items.TryGetValue(key, out var value) ? value as MutationInvocation<TRequest> : null;
            if (state == null || Interlocked.Exchange(ref state.Invoked, 1) != 0)
                throw new InvalidOperationException("A mutation handler must execute exactly once through its validated gate.");
            http.RequestAborted.ThrowIfCancellationRequested();
            var result = await handler(state.Request, http, http.RequestAborted)
                ?? throw new InvalidOperationException("Mutation handlers must return a typed outcome.");
            state.Result = result.IsSuccess
                ? new MutationJsonResult<ShalimarMutationProtocol.SuccessEnvelope<TSuccess>>(200, new(operationName, state.Version, result.Data!))
                : new MutationJsonResult<ShalimarMutationProtocol.RejectedEnvelope<TError>>(409, new(operationName, state.Version, result.Error!));
            return state.Result;
        }
        var builder = endpoints.MapPost(pattern, (Delegate)(Func<HttpContext, Task<IResult>>)Invoke)
            .WithMetadata(new ShalimarMutationMetadata(operationName, pattern, typeof(TRequest), typeof(TSuccess), typeof(TError)));
        builder.Add(endpoint =>
        {
            endpoint.FilterFactories.Insert(0, (_, next) => async invocation =>
            {
                var http = invocation.HttpContext;
                var gate = await http.RequestServices.GetRequiredService<MutationRuntime>().Prepare<TRequest, TSuccess, TError>(http, operationName);
                if (gate.Failure != null) return gate.Failure;
                var state = new MutationInvocation<TRequest>(gate.Request!, gate.Version);
                http.Items.Add(key, state);
                try
                {
                    var result = await next(invocation);
                    if (state.Result == null || !ReferenceEquals(result, state.Result))
                        throw new InvalidOperationException("Mutation filters must return the original typed handler result.");
                    return result;
                }
                finally { http.Items.Remove(key); }
            });
        });
        builder.Finally(endpoint => endpoint.Metadata.Add(ShalimarOutputCachePolicy.Instance));
        return builder;
    }
}

internal sealed class MutationInvocation<T>(T request, string version)
{
    public T Request { get; } = request;
    public string Version { get; } = version;
    public int Invoked;
    public IResult? Result;
}
