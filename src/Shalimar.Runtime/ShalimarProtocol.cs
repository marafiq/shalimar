using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace Shalimar;

/// <summary>The versioned page transport shared by document loads and navigation.</summary>
public static class ShalimarProtocol
{
    public const string MediaType = "application/vnd.shalimar.page.v1+json";
    public const string VersionHeader = "X-Shalimar-Version";
    public const string BootstrapId = "__SHALIMAR_PAGE__";
    internal static readonly JsonSerializerOptions Json = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }

    internal static PageRepresentation Negotiate(HttpRequest request)
    {
        var values = request.Headers.Accept.Select(value => value ?? "").ToArray();
        if (!values.Any(value => value.Contains("application/vnd.shalimar.page.", StringComparison.OrdinalIgnoreCase)))
            return PageRepresentation.Html;
        if (MediaTypeHeaderValue.TryParseList(values, out var accepted) && accepted.Any(value =>
            string.Equals(value.MediaType.Value, MediaType, StringComparison.OrdinalIgnoreCase) && (value.Quality ?? 1) > 0))
            return PageRepresentation.Json;
        return PageRepresentation.Unsupported;
    }

    internal static void SetPrivateHeaders(HttpResponse response)
    {
        response.Headers.CacheControl = "private, no-store";
        var vary = response.Headers.Vary.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        if (vary.Contains("*", StringComparer.Ordinal)) return;
        foreach (var header in new[] { "Accept", VersionHeader })
            if (!vary.Contains(header, StringComparer.OrdinalIgnoreCase)) vary.Add(header);
        response.Headers.Vary = string.Join(", ", vary);
    }
}

internal enum PageRepresentation { Html, Json, Unsupported }

internal sealed record PageEnvelope<TContext, TProps>(string Component, string Url, string Title,
    string AssetVersion, TContext Context, TProps Props)
{
    public int Protocol => 1;
    public string Kind => "page";
}
