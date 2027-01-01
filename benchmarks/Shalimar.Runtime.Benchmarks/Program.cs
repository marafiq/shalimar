using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shalimar;

var mode = args.ElementAtOrDefault(0) ?? "validate";
if (mode is not ("validate" or "warm" or "startup" or "cold-start"))
    throw new ArgumentException("Usage: [validate|warm|startup|cold-start] [samples=15] [operations=100]");
var samples = int.Parse(args.ElementAtOrDefault(1) ?? "15");
var operations = int.Parse(args.ElementAtOrDefault(2) ?? "100");
if (samples < 1 || operations < 1) throw new ArgumentOutOfRangeException(nameof(args));
if (mode == "cold-start") samples = 1;
var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
json.MakeReadOnly(populateMissingResolver: true);
var root = Path.Combine(Path.GetTempPath(), "shalimar-runtime-bench-" + Guid.NewGuid().ToString("N"));
var manifest = Path.Combine(root, "wwwroot", "dist", ".vite", "manifest.json");
Directory.CreateDirectory(Path.GetDirectoryName(manifest)!);
await File.WriteAllTextAsync(manifest, """
{"Shared/main.tsx":{"file":"assets/main-abc123.js","css":["assets/main-def456.css"],"imports":["_shared.js"]},"_shared.js":{"file":"assets/shared-xyz789.js","css":["assets/shared-xyz789.css"]}}
""");
var context = new BenchContext("benchmark-user", "production");
var endpoint = new Endpoint(null, new EndpointMetadataCollection(new ShalimarComponentMetadata(typeof(BenchProps))), "benchmark-page");
var measurements = new List<Measurement>();
var validations = new List<object>();
try
{
    if (mode is "startup" or "cold-start")
    {
        for (var sample = 0; sample < samples; sample++)
        {
            WebApplication? application = null;
            await Measure("host_create_build", 0, sample, 1, () =>
            {
                application = CreateHost();
                return ValueTask.FromResult(0L);
            });
            await using var app = application!;
            await Measure("host_start_including_manifest_version", 0, sample, 1, async () =>
            {
                await app.StartAsync();
                return 0;
            });
            var bytes = await PageBytes(app, new BenchProps("startup"), true);
            using var document = JsonDocument.Parse(bytes);
            var version = document.RootElement.GetProperty("assetVersion").GetString()!;
            if (version.Length != 64) throw new InvalidOperationException("Expected default SHA256 version identity.");
            validations.Add(new { sample, assetVersion = version });
            await app.StopAsync();
        }
    }
    else
    {
        await using var app = CreateHost();
        await app.StartAsync();
        // Removing the manifest after initialization verifies that warm rendering does
        // not depend on reopening this file. It does not prove zero filesystem syscalls.
        File.Delete(manifest);
        foreach (var size in new[] { 1024, 32768, 262144 })
        {
            var emptyBytes = JsonSerializer.SerializeToUtf8Bytes(new BenchProps(""), json).Length;
            var props = new BenchProps(new string('x', size - emptyBytes));
            if (JsonSerializer.SerializeToUtf8Bytes(props, json).Length != size) throw new InvalidOperationException("Incorrect props size.");
            var reference = await PageBytes(app, props, true);
            using var document = JsonDocument.Parse(reference);
            var version = document.RootElement.GetProperty("assetVersion").GetString()!;
            var envelope = new BenchEnvelope("benchProps", "/benchmark?sample=1", "Benchmark page", version, context, props);
            using var comparison = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(envelope, json));
            if (!JsonElement.DeepEquals(document.RootElement, comparison.RootElement)) throw new InvalidOperationException("Comparator differs from page envelope.");
            var html = await PageBytes(app, props, false);
            var htmlText = System.Text.Encoding.UTF8.GetString(html);
            if (!htmlText.Contains("__SHALIMAR_PAGE__", StringComparison.Ordinal) ||
                !htmlText.Contains(System.Text.Encoding.UTF8.GetString(reference), StringComparison.Ordinal))
                throw new InvalidOperationException("Missing HTML bootstrap or mismatched envelope.");
            validations.Add(new { propsBytes = size, jsonBytes = reference.Length, htmlBytes = html.Length, assetVersion = version, manifestRemoved = true });
            if (mode == "validate") continue;
            var cases = new (string Name, Func<ValueTask<long>> Action)[]
            {
                ("page_json_server_only", () => Page(app, props, true)),
                ("page_html_server_only", () => Page(app, props, false)),
                ("direct_stj_envelope_to_stream", async () =>
                {
                    using var stream = new MemoryStream();
                    await JsonSerializer.SerializeAsync(stream, envelope, json);
                    return stream.Length;
                })
            };
            // Warm every case, then rotate order each sample to reduce fixed-order drift.
            foreach (var item in cases) for (var i = 0; i < 100; i++) await item.Action();
            for (var sample = 0; sample < samples; sample++)
            for (var offset = 0; offset < cases.Length; offset++)
            {
                var item = cases[(sample + offset) % cases.Length];
                await Measure(item.Name, size, sample, operations, item.Action);
            }
        }
        await app.StopAsync();
    }
    var summary = measurements.GroupBy(x => (x.Name, x.PropsBytes)).Select(group => new
    {
        name = group.Key.Name, propsBytes = group.Key.PropsBytes, samples = group.Count(),
        microsecondsPerOperation = Statistics(group.Select(x => x.Milliseconds * 1000 / x.Operations)),
        allocatedBytesPerOperation = Statistics(group.Select(x => (double)x.AllocatedBytes / x.Operations)),
        outputBytesPerOperation = Statistics(group.Select(x => (double)x.OutputBytes / x.Operations))
    });
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        mode, samples, operations, utc = DateTimeOffset.UtcNow,
        environment = new
        {
            framework = RuntimeInformation.FrameworkDescription, os = RuntimeInformation.OSDescription,
            architecture = RuntimeInformation.ProcessArchitecture.ToString(), processors = Environment.ProcessorCount,
            serverGc = System.Runtime.GCSettings.IsServerGC, stopwatchFrequency = Stopwatch.Frequency,
            cpu = Read("/proc/cpuinfo")?.Split('\n').FirstOrDefault(line => line.StartsWith("model name", StringComparison.Ordinal)),
            cpuQuota = Read("/sys/fs/cgroup/cpu.max"), memoryLimit = Read("/sys/fs/cgroup/memory.max"),
            runtimeAssemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(ShalimarProtocol).Assembly.Location))),
            benchmarkAssemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(BenchProps).Assembly.Location))),
            tieredCompilation = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation"),
            tieredPgo = Environment.GetEnvironmentVariable("DOTNET_TieredPGO")
        }, validations, summary, measurements
    }, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
}
finally { Directory.Delete(root, true); }

WebApplication CreateHost()
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        EnvironmentName = Environments.Production, ContentRootPath = root,
        WebRootPath = Path.Combine(root, "wwwroot"), ApplicationName = typeof(BenchProps).Assembly.GetName().Name
    });
    builder.Logging.ClearProviders();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Services.AddShalimar<BenchContext>();
    return builder.Build();
}
DefaultHttpContext Request(IServiceProvider services, Stream body, bool pageJson)
{
    var http = new DefaultHttpContext { RequestServices = services };
    http.Request.Method = "GET";
    http.Request.Path = "/benchmark";
    http.Request.QueryString = new QueryString("?sample=1");
    http.Request.Headers.Accept = pageJson ? ShalimarProtocol.MediaType : "text/html";
    http.SetEndpoint(endpoint);
    http.Response.Body = body;
    return http;
}
async ValueTask<long> Page(WebApplication app, BenchProps props, bool pageJson)
{
    await using var scope = app.Services.CreateAsyncScope();
    using var body = new MemoryStream();
    var http = Request(scope.ServiceProvider, body, pageJson);
    var result = await http.RenderComponent<BenchContext, BenchProps>(context, props, "Benchmark page");
    await result.ExecuteAsync(http);
    if (http.Response.StatusCode != 200 || body.Length == 0) throw new InvalidOperationException("Unsuccessful page.");
    return body.Length;
}
async Task<byte[]> PageBytes(WebApplication app, BenchProps props, bool pageJson)
{
    await using var scope = app.Services.CreateAsyncScope();
    using var body = new MemoryStream();
    var http = Request(scope.ServiceProvider, body, pageJson);
    await (await http.RenderComponent<BenchContext, BenchProps>(context, props, "Benchmark page")).ExecuteAsync(http);
    if (http.Response.StatusCode != 200 || http.Response.Headers.CacheControl != "private, no-store") throw new InvalidOperationException("Unsuccessful page or missing cache guard.");
    return body.ToArray();
}
async Task Measure(string name, int propsBytes, int sample, int count, Func<ValueTask<long>> action)
{
    var allocated = GC.GetTotalAllocatedBytes(precise: true);
    var start = Stopwatch.GetTimestamp();
    long bytes = 0;
    for (var i = 0; i < count; i++) bytes += await action();
    var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    var allocation = GC.GetTotalAllocatedBytes(precise: true) - allocated;
    measurements.Add(new Measurement(name, propsBytes, sample, count, elapsed, allocation, bytes));
}
static object Statistics(IEnumerable<double> values)
{
    var sorted = values.Order().ToArray();
    var middle = sorted.Length / 2;
    return new { median = sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2, min = sorted[0], max = sorted[^1] };
}
static string? Read(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : null;
internal sealed record BenchContext(string User, string Environment);
internal sealed record BenchProps(string Data);
internal sealed record BenchEnvelope(string Component, string Url, string Title, string AssetVersion, BenchContext Context, BenchProps Props)
{
    public int Protocol => 1;
    public string Kind => "page";
}
internal sealed record Measurement(string Name, int PropsBytes, int Sample, int Operations, double Milliseconds, long AllocatedBytes, long OutputBytes);
