using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shalimar;

var mode = args.ElementAtOrDefault(0) ?? "validate";
if (mode is not ("validate" or "warm")) throw new ArgumentException("Usage: validate|warm [samples=15] [operations=100]");
var samples = int.Parse(args.ElementAtOrDefault(1) ?? "15");
var operations = int.Parse(args.ElementAtOrDefault(2) ?? "100");
if (samples < 1 || operations < 1) throw new ArgumentOutOfRangeException(nameof(args));
const string version = "benchmark-v1";
const string cookieName = "BenchmarkAntiforgery";
const string operationName = "benchmarkMutation";
var measurement = new Measurements();
var validation = new List<object>();
var inputJson = ShalimarMutationProtocol.InputJsonOptions;
var root = Path.Combine(Path.GetTempPath(), "shalimar-mutation-bench-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(root, "wwwroot", "dist", ".vite"));
await File.WriteAllTextAsync(Path.Combine(root, "wwwroot", "dist", ".vite", "manifest.json"),
    "{\"Shared/main.tsx\":{\"file\":\"assets/main.js\"}}");
try
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions
    {
        EnvironmentName = Environments.Production, ContentRootPath = root,
        WebRootPath = Path.Combine(root, "wwwroot"), ApplicationName = typeof(MutationRequest).Assembly.GetName().Name
    });
    builder.Logging.ClearProviders();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Services.AddShalimar<MutationBenchContext>(options => options.AssetVersion = version);
    builder.Services.AddShalimarMutations();
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    builder.Services.Configure<AntiforgeryOptions>(options =>
    {
        options.Cookie.Name = cookieName;
        options.HeaderName = ShalimarMutationProtocol.AntiforgeryHeader;
    });
    await using var app = builder.Build();
    app.MapMutation<MutationRequest, MutationAccepted, MutationRejected>("benchmarkMutation", "/benchmark/mutation",
        (request, http, cancellation) => ValueTask.FromResult(MutationResult<MutationAccepted, MutationRejected>.Success(Accept(request))));
    await app.StartAsync();
    var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
        .OfType<RouteEndpoint>().Single(endpoint => endpoint.RoutePattern.RawText == "/benchmark/mutation");
    var handler = endpoint.RequestDelegate ?? throw new InvalidOperationException("Missing mutation request delegate.");
    var attribute = typeof(MutationRequest).Assembly.GetCustomAttribute<MutationCatalogAttribute>()
        ?? throw new InvalidOperationException("Missing generated catalog.");
    var catalog = (IMutationCatalog)Activator.CreateInstance(attribute.CatalogType)!;
    var schema = catalog.Contracts.Single(contract => contract.OperationName == operationName).Input;
    var antiforgery = app.Services.GetRequiredService<IAntiforgery>();
    var tokenContext = new DefaultHttpContext { RequestServices = app.Services };
    tokenContext.Request.Scheme = "https";
    tokenContext.Request.Host = new HostString("benchmark.test");
    var tokens = antiforgery.GetAndStoreTokens(tokenContext);
    if (tokens.CookieToken == null || tokens.RequestToken == null) throw new InvalidOperationException("Missing real antiforgery tokens.");
    foreach (var size in new[] { 1024, 32768, 262144 })
    {
        var payload = Fixture.Create(size);
        var cases = new[] { "mutation_pipeline", "aspnet_fixed_json", "aspnet_fixed_json_with_antiforgery" };
        byte[]? expected = null;
        foreach (var name in cases)
        {
            var bytes = await Execute(name, payload, capture: true);
            using var actual = JsonDocument.Parse(bytes.Data!);
            if (expected == null) expected = bytes.Data;
            else
            {
                using var reference = JsonDocument.Parse(expected);
                if (!JsonElement.DeepEquals(reference.RootElement, actual.RootElement)) throw new InvalidOperationException("Comparator response differs.");
            }
        }
        validation.Add(new { bodyBytes = size, payload.Lines, payload.JsonNodes, payload.PaddingBytes, responseBytes = expected!.Length });
        using var parsed = JsonDocument.Parse(payload.Body);
        if (schema.Validate(parsed.RootElement).Count != 0) throw new InvalidOperationException("Fixture fails schema.");
        var inputValue = JsonSerializer.Deserialize<MutationRequest>(payload.Body, inputJson)!;
        var envelope = new SuccessEnvelope(operationName, version, Accept(inputValue));
        if (mode == "validate") continue;
        var actions = cases.Select(name => (Name: name, Action: (Func<ValueTask<long>>)(async () => (await Execute(name, payload, false)).Length))).ToList();
        actions.Add(("schema_only_preparsed", () =>
        {
            if (schema.Validate(parsed.RootElement).Count != 0) throw new InvalidOperationException("Invalid fixture.");
            return ValueTask.FromResult(0L);
        }));
        actions.Add(("deserialize_only", async () =>
        {
            using var input = new MemoryStream(payload.Body, writable: false);
            var value = await JsonSerializer.DeserializeAsync<MutationRequest>(input, inputJson);
            if (value?.Lines.Length != payload.Lines) throw new InvalidOperationException("Incorrect deserialization.");
            return 0L;
        }));
        actions.Add(("serialize_result_only", async () =>
        {
            using var output = new MemoryStream();
            await JsonSerializer.SerializeAsync(output, envelope, Fixture.Json);
            return output.Length;
        }));
        foreach (var action in actions) for (var i = 0; i < 100; i++) await action.Action();
        for (var sample = 0; sample < samples; sample++)
        for (var offset = 0; offset < actions.Count; offset++)
        {
            var action = actions[(sample + offset) % actions.Count];
            await measurement.Record(action.Name, size, sample, operations, action.Action);
        }
    }
    await app.StopAsync();
    measurement.Print(mode, samples, operations, validation);

    async ValueTask<(long Length, byte[]? Data)> Execute(string name, Payload payload, bool capture)
    {
        await using var scope = app.Services.CreateAsyncScope();
        using var input = new MemoryStream(payload.Body, writable: false);
        using var output = new MemoryStream();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Method = "POST"; http.Request.Scheme = "https"; http.Request.Host = new HostString("benchmark.test");
        http.Request.Path = "/benchmark/mutation";
        http.Request.ContentType = ShalimarMutationProtocol.MediaType;
        http.Request.ContentLength = payload.Body.Length;
        http.Request.Body = input; http.Response.Body = output;
        http.Request.Headers.Accept = ShalimarMutationProtocol.MediaType;
        http.Request.Headers[ShalimarProtocol.VersionHeader] = version;
        http.Request.Headers[ShalimarMutationProtocol.AntiforgeryHeader] = tokens.RequestToken;
        http.Request.Headers.Cookie = cookieName + "=" + tokens.CookieToken;
        http.SetEndpoint(endpoint);
        if (name == "mutation_pipeline") await handler(http);
        else
        {
            if (name == "aspnet_fixed_json_with_antiforgery") await antiforgery.ValidateRequestAsync(http);
            var request = await http.Request.ReadFromJsonAsync<MutationRequest>(inputJson) ?? throw new InvalidOperationException("Null request.");
            await http.Response.WriteAsJsonAsync(new SuccessEnvelope(operationName, version, Accept(request)), Fixture.Json);
        }
        if (http.Response.StatusCode != 200 || output.Length == 0)
            throw new InvalidOperationException($"{name} returned {http.Response.StatusCode}: {System.Text.Encoding.UTF8.GetString(output.ToArray())}");
        return (output.Length, capture ? output.ToArray() : null);
    }
}
finally { Directory.Delete(root, true); }
static MutationAccepted Accept(MutationRequest request) => new(request.Lines.Length, request.Lines[0].Price, "benchmark-receipt");
internal sealed record SuccessEnvelope(string Mutation, string AssetVersion, MutationAccepted Data)
{
    public int Protocol => 1;
    public string Kind => "success";
}
