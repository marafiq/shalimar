using System.IO.Pipelines;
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
        // Buffer the complete envelope before touching the response. A disabled pause
        // threshold is intentional: there is no reader until serialization succeeds.
        // Pipe's framework-owned pool avoids repeated contiguous payload allocations.
        var buffer = new Pipe(new PipeOptions(pauseWriterThreshold: 0, resumeWriterThreshold: 0,
            useSynchronizationContext: false));
        var writerCompleted = false;
        try
        {
            await JsonSerializer.SerializeAsync(buffer.Writer, envelope, ShalimarProtocol.Json, token);
            await buffer.Writer.CompleteAsync();
            writerCompleted = true;
            var read = await buffer.Reader.ReadAsync(token);
            token.ThrowIfCancellationRequested();
            if (read.IsCanceled) throw new OperationCanceledException(token);
            var bytes = read.Buffer;
            ShellParts? shell = null;
            if (representation == PageRepresentation.Json)
            {
                http.Response.ContentType = ShalimarProtocol.MediaType;
                http.Response.ContentLength = bytes.Length;
            }
            else
            {
                shell = http.RequestServices.GetRequiredService<ShellRenderer>()
                    .RenderParts(title, assets, http.Request.PathBase.ToUriComponent());
                http.Response.ContentType = "text/html; charset=utf-8";
                await http.Response.WriteAsync(shell.Prefix, token);
            }
            foreach (var segment in bytes)
                await http.Response.Body.WriteAsync(segment, token);
            if (shell != null) await http.Response.WriteAsync(shell.Suffix, token);
            buffer.Reader.AdvanceTo(bytes.End);
        }
        finally
        {
            // Release rented buffers even when serialization, response writing, or
            // cancellation fails before the reader has consumed any of the sequence.
            try { if (!writerCompleted) await buffer.Writer.CompleteAsync(); }
            finally { await buffer.Reader.CompleteAsync(); }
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
