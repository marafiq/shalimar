using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Shalimar;

internal sealed class ShalimarPageResult<TContext, TProps>(TContext context, TProps props, string title) : IResult where TContext : class
{
    public async Task ExecuteAsync(HttpContext http)
    {
        var token = http.RequestAborted;
        token.ThrowIfCancellationRequested();
        var metadata = ShalimarExtensions.ValidateProps(http, props);
        var application = http.RequestServices.GetRequiredService<IShalimarApplication>();
        if (typeof(TContext) != application.ContextType || context is null)
            throw new InvalidOperationException("Shalimar: Render the exact configured, non-null application context type.");
        ShalimarProtocol.SetPrivateHeaders(http.Response);
        // Do not replace an application-selected status with a successful page.
        if (http.Response.StatusCode != StatusCodes.Status200OK) return;
        var representation = ShalimarProtocol.Negotiate(http.Request);
        if (representation == PageRepresentation.Unsupported)
        {
            http.Response.StatusCode = StatusCodes.Status406NotAcceptable;
            return;
        }
        var assets = http.RequestServices.GetRequiredService<ShalimarAssets>().Snapshot;
        if (representation == PageRepresentation.Json && http.Response.StatusCode == StatusCodes.Status200OK &&
            http.Request.Headers.TryGetValue(ShalimarProtocol.VersionHeader, out var version) &&
            (version.Count != 1 || !string.Equals(version[0], assets.Version, StringComparison.Ordinal)))
        {
            http.Response.StatusCode = StatusCodes.Status409Conflict;
            http.Response.ContentType = ShalimarProtocol.MediaType;
            await http.Response.WriteAsync("{\"protocol\":1,\"kind\":\"reload\"}", token);
            return;
        }
        var url = http.Request.GetEncodedPathAndQuery();
        if (url.Length == 0) url = "/";
        if (!url.StartsWith('/') || url.StartsWith("//", StringComparison.Ordinal) || url.Contains('#') || url.Contains('\\'))
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        var envelope = new PageEnvelope<TContext, TProps>(metadata.ComponentId, url, title, assets.Version, context, props);
        using var buffer = new MemoryStream();
        await JsonSerializer.SerializeAsync(buffer, envelope, ShalimarProtocol.Json, token);
        token.ThrowIfCancellationRequested();
        if (representation == PageRepresentation.Json)
        {
            http.Response.ContentType = ShalimarProtocol.MediaType;
            http.Response.ContentLength = buffer.Length;
            buffer.Position = 0;
            await buffer.CopyToAsync(http.Response.Body, token);
        }
        else
        {
            var json = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, checked((int)buffer.Length));
            var html = http.RequestServices.GetRequiredService<ShellRenderer>().Render(json, title, assets, http.Request.PathBase.ToUriComponent());
            http.Response.ContentType = "text/html; charset=utf-8";
            await http.Response.WriteAsync(html, token);
        }
    }
}

internal sealed class ShalimarFactoryPageResult<TProps>(TProps props, string title) : IResult
{
    public async Task ExecuteAsync(HttpContext http)
    {
        http.RequestAborted.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(title);
        ShalimarExtensions.ValidateProps(http, props);
        var result = await http.RequestServices.GetRequiredService<IShalimarApplication>().CreatePageAsync(http, props, title);
        await result.ExecuteAsync(http);
    }
}
