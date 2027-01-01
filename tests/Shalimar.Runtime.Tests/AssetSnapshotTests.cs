using System.Net;
using Xunit;

namespace Shalimar.Runtime.Tests;

public class AssetSnapshotTests
{
    private const string Manifest = """
        { "Shared/main.tsx": { "file": "assets/main.abc.js", "css": ["assets/main.abc.css"], "imports": ["_shared.js"] },
          "_shared.js": { "file": "assets/shared.abc.js", "css": ["assets/shared.abc.css"] } }
        """;

    [Fact]
    public async Task ProductionManifestIsReadAtStartupOnly()
    {
        await using var fixture = await PageServer.Start(manifest: Manifest, production: true);
        File.Delete(Path.Combine(fixture.App.Environment.WebRootPath, "dist", ".vite", "manifest.json"));
        var html = await fixture.Client.GetStringAsync("/page");
        Assert.Contains("src=\"/dist/assets/main.abc.js\"", html);
        Assert.Contains("href=\"/dist/assets/shared.abc.css\"", html);
        Assert.Contains("href=\"/dist/assets/main.abc.css\"", html);
        Assert.DoesNotContain("/@vite/client", html);
        using var response = await PageProtocolTests.SendPage(fixture.Client, "/page");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DefaultVersionIsDeterministicAndChangesWithManifest()
    {
        await using var first = await PageServer.Start(manifest: Manifest, production: true, optionsConfigure: options => options.AssetVersion = null);
        await using var second = await PageServer.Start(manifest: Manifest, production: true, optionsConfigure: options => options.AssetVersion = null);
        await using var changed = await PageServer.Start(manifest: Manifest.Replace("main.abc.js", "main.def.js"), production: true,
            optionsConfigure: options => options.AssetVersion = null);
        using var firstResponse = await PageProtocolTests.SendPage(first.Client, "/page", version: null);
        using var secondResponse = await PageProtocolTests.SendPage(second.Client, "/page", version: null);
        using var changedResponse = await PageProtocolTests.SendPage(changed.Client, "/page", version: null);
        var version = (await PageProtocolTests.Json(firstResponse)).GetProperty("assetVersion").GetString();
        Assert.Equal(version, (await PageProtocolTests.Json(secondResponse)).GetProperty("assetVersion").GetString());
        Assert.NotEqual(version, (await PageProtocolTests.Json(changedResponse)).GetProperty("assetVersion").GetString());
        Assert.Equal(64, version!.Length);
    }

    [Fact]
    public async Task LegacyClientManifestCannotSilentlySelectAnotherApplicationEntry()
    {
        var legacyManifest = Manifest.Replace("Shared/main.tsx", "Client/main.tsx");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PageServer.Start(manifest: legacyManifest, production: true));
        Assert.Contains("Shared/main.tsx", error.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-json")]
    [InlineData("{}")]
    [InlineData("{\"Shared/main.tsx\":null}")]
    [InlineData("{\"Shared/main.tsx\":{\"file\":\"../outside.js\"}}")]
    [InlineData("{\"Shared/main.tsx\":{\"file\":\"assets/a.js\",\"imports\":[\"missing\"]}}")]
    public async Task MissingOrMalformedProductionAssetsFailAtHostStartup(string? manifest)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => PageServer.Start(manifest: manifest, production: true));
        Assert.Contains("Shalimar:", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("with spaces")]
    [InlineData("line\nbreak")]
    [InlineData("non-ascii-λ")]
    public async Task VersionMustBeSafeForRequestHeaders(string version)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => PageServer.Start(optionsConfigure: options => options.AssetVersion = version));
        Assert.Contains("AssetVersion", error.Message);
    }
}
