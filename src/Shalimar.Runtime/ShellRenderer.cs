using System.Text.Encodings.Web;

namespace Shalimar;

/// <summary>Renders the document shell from the same serialized envelope returned for navigation.</summary>
public sealed class ShellRenderer
{
    internal ShellParts RenderParts(string title, AssetSnapshot assets, string pathBase)
    {
        static string Escape(string value) => HtmlEncoder.Default.Encode(value);
        var css = string.Join("\n", assets.CssPaths.Select(path => $"<link rel=\"stylesheet\" href=\"{Escape(pathBase + path)}\">"));
        var hmr = assets.Development ? $"<script type=\"module\" src=\"{Escape(pathBase + "/@vite/client")}\"></script>" : "";
        var prefix = $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
                <meta charset="UTF-8">
                <meta name="viewport" content="width=device-width, initial-scale=1.0">
                <title>{{Escape(title)}}</title>
                {{css}}
            </head>
            <body>
                <div id="root"></div>
                <script id="{{ShalimarProtocol.BootstrapId}}" type="application/json">
            """;
        var suffix = $$"""
            </script>
                {{hmr}}
                <script type="module" src="{{Escape(pathBase + assets.ScriptPath)}}"></script>
            </body>
            </html>
            """;
        return new ShellParts(prefix, suffix);
    }
}

internal sealed record ShellParts(string Prefix, string Suffix);
