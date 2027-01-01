using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace Shalimar;

/// <summary>Immutable asset state initialized by the host, never by a request.</summary>
internal sealed class ShalimarAssets(IWebHostEnvironment environment, IShalimarApplication application) : IHostedService
{
    private AssetSnapshot? _snapshot;
    internal AssetSnapshot Snapshot => _snapshot ?? throw new InvalidOperationException("Shalimar: Asset snapshot has not been initialized. Start the application host before serving pages.");

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var assembly = Assembly.Load(new AssemblyName(environment.ApplicationName));
        var identity = assembly.ManifestModule.ModuleVersionId.ToString("N") + ":" + typeof(ShalimarAssets).Assembly.ManifestModule.ModuleVersionId.ToString("N");
        byte[] manifest = [];
        string script;
        string[] css;
        if (environment.IsDevelopment())
        {
            script = "/Shared/main.tsx";
            css = [];
        }
        else
        {
            var path = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "dist", ".vite", "manifest.json");
            try { manifest = await File.ReadAllBytesAsync(path, cancellationToken); }
            catch (FileNotFoundException ex) { throw new InvalidOperationException($"Shalimar: Vite manifest not found at '{path}'. Build the application assets before starting production.", ex); }
            catch (DirectoryNotFoundException ex) { throw new InvalidOperationException($"Shalimar: Vite manifest not found at '{path}'. Build the application assets before starting production.", ex); }
            Dictionary<string, ManifestEntry>? entries;
            try { entries = JsonSerializer.Deserialize<Dictionary<string, ManifestEntry>>(manifest, ShalimarProtocol.Json); }
            catch (JsonException ex) { throw new InvalidOperationException($"Shalimar: Invalid Vite manifest at '{path}'.", ex); }
            if (entries == null || !entries.TryGetValue("Shared/main.tsx", out var entry) || entry == null || string.IsNullOrEmpty(entry.File))
                throw new InvalidOperationException("Shalimar: Vite manifest must contain a Shared/main.tsx entry with a file.");
            script = AssetPath(entry.File);
            var styles = new List<string>();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            void CollectStyles(string key)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!visited.Add(key)) return;
                if (!entries.TryGetValue(key, out var item) || item == null)
                    throw new InvalidOperationException($"Shalimar: Vite manifest references missing import '{key}'.");
                foreach (var import in item.Imports ?? []) CollectStyles(import);
                foreach (var style in item.Css ?? [])
                {
                    var asset = AssetPath(style);
                    if (!styles.Contains(asset, StringComparer.Ordinal)) styles.Add(asset);
                }
            }
            CollectStyles("Shared/main.tsx");
            css = styles.ToArray();
        }
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity).Concat(manifest).ToArray())).ToLowerInvariant();
        var version = application.AssetVersion ?? fingerprint;
        if (string.IsNullOrWhiteSpace(version) || version.Any(character => character < 0x21 || character > 0x7e)) throw new InvalidOperationException("Shalimar: AssetVersion must be non-empty and contain only visible ASCII characters for transport in HTTP headers.");
        cancellationToken.ThrowIfCancellationRequested();
        _snapshot = new AssetSnapshot(version, script, Array.AsReadOnly(css), environment.IsDevelopment());
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static string AssetPath(string file)
    {
        if (string.IsNullOrWhiteSpace(file) || file.StartsWith('/') || file.Contains('\\') || file.Contains(':') || file.Contains('?') || file.Contains('#') ||
            file.Any(char.IsControl) || file.Split('/').Any(part => part is "" or "." or ".."))
            throw new InvalidOperationException($"Shalimar: Invalid relative asset path '{file}' in Vite manifest.");
        return "/dist/" + string.Join('/', file.Split('/').Select(Uri.EscapeDataString));
    }

    private sealed class ManifestEntry
    {
        public string? File { get; init; }
        public string[]? Css { get; init; }
        public string[]? Imports { get; init; }
    }
}

internal sealed record AssetSnapshot(string Version, string ScriptPath, IReadOnlyList<string> CssPaths, bool Development);
