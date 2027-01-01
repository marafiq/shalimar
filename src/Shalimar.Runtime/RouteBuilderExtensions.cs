using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Shalimar;

/// <summary>
/// Extension methods for configuring Shalimar routes.
/// </summary>
public static class RouteBuilderExtensions
{
    /// <summary>
    /// Marks this endpoint as a component route with associated props type.
    /// </summary>
    public static RouteHandlerBuilder AsComponent<TProps>(this RouteHandlerBuilder builder)
    {
        // Runtime identity and props validation; the compiler independently resolves this declaration.
        builder.WithMetadata(new ShalimarComponentMetadata(typeof(TProps)));
        builder.Finally(endpoint => endpoint.Metadata.Add(ShalimarOutputCachePolicy.Instance));
        return builder;
    }

    /// <summary>
    /// Associates a JSX file with this component route.
    /// </summary>
    public static RouteHandlerBuilder WithJsxFile(this RouteHandlerBuilder builder, string path)
    {
        builder.WithMetadata(new ShalimarJsxFileMetadata(path));
        return builder;
    }
}

/// <summary>
/// Metadata indicating this route is a Shalimar component.
/// </summary>
public record ShalimarComponentMetadata(Type PropsType)
{
    /// <summary>Matches the compiler's ComponentProps key, including closed generic props.</summary>
    public string ComponentId { get; } = ComponentKey(PropsType);

    private static string ComponentKey(Type type)
    {
        var name = type.Name.Split('`')[0];
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }
}

/// <summary>
/// Metadata for the JSX file path.
/// </summary>
public record ShalimarJsxFileMetadata(string Path);
