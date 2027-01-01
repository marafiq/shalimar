using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Shalimar;

/// <summary>Version-one mutation transport. Failed or cancelled writes must never be automatically replayed.</summary>
public static class ShalimarMutationProtocol
{
    public const string MediaType = "application/vnd.shalimar.mutation.v1+json";
    public const string AntiforgeryHeader = "X-Shalimar-CSRF";
    public const string TokenPath = "/_shalimar/mutation-token";

    /// <summary>The fixed read-only input profile, independent from the response serializer.</summary>
    public static JsonSerializerOptions InputJsonOptions { get; } = CreateInputOptions(64);

    internal static JsonSerializerOptions CreateInputOptions(int maximumDepth)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowDuplicateProperties = false,
            RespectRequiredConstructorParameters = true,
            RespectNullableAnnotations = true,
            AllowOutOfOrderMetadataProperties = true,
            MaxDepth = maximumDepth
        };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }

    internal static bool Accepts(HttpRequest request) =>
        MediaTypeHeaderValue.TryParseList(request.Headers.Accept.Select(x => x ?? "").ToArray(), out var values) &&
        values.Any(value => string.Equals(value.MediaType.Value, MediaType, StringComparison.OrdinalIgnoreCase) && (value.Quality ?? 1) > 0);

    internal static bool HasContentType(HttpRequest request) =>
        MediaTypeHeaderValue.TryParse(request.ContentType, out var value) &&
        string.Equals(value.MediaType.Value, MediaType, StringComparison.OrdinalIgnoreCase) &&
        (!value.Charset.HasValue || string.Equals(value.Charset.Value, "utf-8", StringComparison.OrdinalIgnoreCase));

    internal static IResult Invalid(string mutation, string version, int status, string code) =>
        new MutationJsonResult<InvalidEnvelope>(status, new(mutation, version, code));

    internal sealed record InvalidEnvelope(string Mutation, string AssetVersion, string Code)
    {
        public int Protocol => 1;
        public string Kind => "invalid";
    }
    internal sealed record IncompatibleEnvelope(string Mutation, string AssetVersion)
    {
        public int Protocol => 1;
        public string Kind => "incompatible";
    }
    internal sealed record ValidationEnvelope(string Mutation, string AssetVersion, IReadOnlyList<MutationValidationError> Errors)
    {
        public int Protocol => 1;
        public string Kind => "validation";
    }
    internal sealed record SuccessEnvelope<T>(string Mutation, string AssetVersion, T Data)
    {
        public int Protocol => 1;
        public string Kind => "success";
    }
    internal sealed record RejectedEnvelope<T>(string Mutation, string AssetVersion, T Error)
    {
        public int Protocol => 1;
        public string Kind => "rejected";
    }
    internal sealed record TokenEnvelope(string Token, string AssetVersion)
    {
        public int Protocol => 1;
        public string Kind => "token";
    }
}

internal sealed class MutationJsonResult<T>(int status, T envelope) : IResult
{
    public async Task ExecuteAsync(HttpContext http)
    {
        var token = http.RequestAborted;
        token.ThrowIfCancellationRequested();
        var buffer = new Pipe(new PipeOptions(pauseWriterThreshold: 0, resumeWriterThreshold: 0, useSynchronizationContext: false));
        var completed = false;
        try
        {
            await JsonSerializer.SerializeAsync(buffer.Writer, envelope, ShalimarProtocol.Json, token);
            await buffer.Writer.CompleteAsync();
            completed = true;
            var read = await buffer.Reader.ReadAsync(token);
            token.ThrowIfCancellationRequested();
            if (read.IsCanceled) throw new OperationCanceledException(token);
            ShalimarProtocol.SetPrivateHeaders(http.Response);
            http.Response.StatusCode = status;
            http.Response.ContentType = ShalimarMutationProtocol.MediaType;
            http.Response.ContentLength = read.Buffer.Length;
            foreach (var segment in read.Buffer) await http.Response.Body.WriteAsync(segment, token);
            buffer.Reader.AdvanceTo(read.Buffer.End);
        }
        finally
        {
            try { if (!completed) await buffer.Writer.CompleteAsync(); }
            finally { await buffer.Reader.CompleteAsync(); }
        }
    }
}
