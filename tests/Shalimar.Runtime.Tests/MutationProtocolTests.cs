using Shalimar;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shalimar.Runtime.Tests;
using Xunit;

[assembly: MutationCatalog(typeof(TestMutationCatalog))]

namespace Shalimar.Runtime.Tests;

public sealed record WriteRequest(string Name, List<string> Tags);
public sealed record WriteSuccess(string Name);
public sealed record WriteError(string Reason);

public sealed class TestMutationCatalog : IMutationCatalog
{
    public IReadOnlyList<MutationContract> Contracts { get; } = new[] { "write", "reject", "slow", "filtered", "twice", "missing-route", "admin" }
        .Select(name => new MutationContract(name, "/" + name, typeof(WriteRequest), typeof(WriteSuccess), typeof(WriteError),
            new MutationInputSchema(new(MutationSchemaKind.Object, properties:
            [new("name", new(MutationSchemaKind.String)), new("tags", new(MutationSchemaKind.Array, children: [new(MutationSchemaKind.String)]))]),
                new Dictionary<string, MutationSchemaNode>())))
        .Append(new MutationContract("serialization", "/serialization", typeof(WriteRequest), typeof(FragileSuccess), typeof(WriteError),
            new MutationInputSchema(new(MutationSchemaKind.Object, properties:
            [new("name", new(MutationSchemaKind.String)), new("tags", new(MutationSchemaKind.Array, children: [new(MutationSchemaKind.String)]))]), new Dictionary<string, MutationSchemaNode>())))
        .Append(MutationBindingTests.Contract)
        .Append(MutationBindingTests.RootContract)
        .ToArray();
}

public class MutationProtocolTests
{
    private const string Valid = "{\"name\":\"Ada\",\"tags\":[\"one\"]}";

    [Fact]
    public async Task ChangedEndpointMethodMetadataCannotTurnMutationIntoGet()
    {
        var calls = 0;
        await using var server = await Start(app => app.MapMutation<WriteRequest, WriteSuccess, WriteError>("write", "/write", (input, http, ct) =>
        {
            Interlocked.Increment(ref calls);
            return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name)));
        }).AddEndpointFilter(async (context, next) => { Interlocked.Increment(ref calls); return await next(context); })
            .WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(["GET"])));
        using var request = Request(await Token(server.Client));
        request.Method = HttpMethod.Get;
        using var response = await server.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Contains("POST", response.Content.Headers.Allow);
        Assert.Equal("unsupported_method", (await PageProtocolTests.Json(response)).GetProperty("code").GetString());
        Assert.Equal(0, calls);
        PageProtocolTests.Private(response);
    }

    [Theory]
    [InlineData("bad-accept", 406, "invalid", "unsupported_protocol")]
    [InlineData("missing-version", 400, "invalid", "missing_version")]
    [InlineData("stale", 409, "incompatible", null)]
    [InlineData("no-csrf", 400, "invalid", "invalid_csrf")]
    [InlineData("wrong-csrf", 400, "invalid", "invalid_csrf")]
    [InlineData("content", 415, "invalid", "unsupported_content_type")]
    [InlineData("malformed", 400, "invalid", "malformed_json")]
    [InlineData("duplicate", 400, "invalid", "malformed_json")]
    [InlineData("unknown", 422, "validation", null)]
    [InlineData("missing", 422, "validation", null)]
    [InlineData("null-item", 422, "validation", null)]
    [InlineData("null-root", 422, "validation", null)]
    [InlineData("depth", 400, "invalid", "malformed_json")]
    [InlineData("oversize", 413, "invalid", "body_too_large")]
    [InlineData("chunked", 413, "invalid", "body_too_large")]
    public async Task RejectedInputNeverReachesApplicationFilterOrHandler(string scenario, int status, string kind, string? code)
    {
        var calls = 0;
        var filters = 0;
        await using var server = await Start(app => app.MapMutation<WriteRequest, WriteSuccess, WriteError>("write", "/write", (input, http, ct) =>
        {
            Interlocked.Increment(ref calls);
            return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name)));
        }).AddEndpointFilter(async (context, next) => { Interlocked.Increment(ref filters); return await next(context); }),
            services => services.AddShalimarMutations(options => { options.MaximumBodyBytes = 256; options.MaximumJsonDepth = 4; }));
        var token = await Token(server.Client);
        var body = scenario switch
        {
            "malformed" => "{", "duplicate" => "{\"name\":\"one\",\"name\":\"two\",\"tags\":[]}",
            "unknown" => "{\"name\":\"Ada\",\"tags\":[],\"secret\":true}", "missing" => "{\"tags\":[]}",
            "null-item" => "{\"name\":\"Ada\",\"tags\":[null]}", "null-root" => "null",
            "depth" => "{\"name\":\"Ada\",\"tags\":[[[[[]]]]]}", "oversize" or "chunked" => new string('x', 257), _ => Valid
        };
        using var request = Request(token, body);
        if (scenario == "bad-accept") request.Headers.Remove("Accept");
        if (scenario == "missing-version") request.Headers.Remove(ShalimarProtocol.VersionHeader);
        if (scenario == "stale") { request.Headers.Remove(ShalimarProtocol.VersionHeader); request.Headers.Add(ShalimarProtocol.VersionHeader, "old"); }
        if (scenario == "no-csrf") request.Headers.Remove(ShalimarMutationProtocol.AntiforgeryHeader);
        if (scenario == "wrong-csrf") { request.Headers.Remove(ShalimarMutationProtocol.AntiforgeryHeader); request.Headers.Add(ShalimarMutationProtocol.AntiforgeryHeader, "wrong"); }
        if (scenario == "content") request.Content!.Headers.ContentType = new("application/json");
        if (scenario == "chunked") { request.Headers.TransferEncodingChunked = true; }
        using var response = await server.Client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        var json = await PageProtocolTests.Json(response);
        Assert.Equal(kind, json.GetProperty("kind").GetString());
        if (code != null) Assert.Equal(code, json.GetProperty("code").GetString());
        Assert.Equal(0, calls);
        Assert.Equal(0, filters);
        PageProtocolTests.Private(response);
    }

    [Fact]
    public async Task SuccessAndDomainRejectionUseTypedEnvelopeAndFixedSerializer()
    {
        var calls = 0;
        await using var server = await Start(app =>
        {
            app.MapMutation<WriteRequest, WriteSuccess, WriteError>("write", "/write", (input, http, ct) =>
            { Interlocked.Increment(ref calls); return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name))); });
            app.MapMutation<WriteRequest, WriteSuccess, WriteError>("reject", "/reject", (input, http, ct) =>
                ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Rejected(new("business-rule"))));
        }, services => services.ConfigureHttpJsonOptions(options => options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseUpper), pathBase: "/mounted");
        var token = await Token(server.Client, "/mounted");
        using var request = Request(token, Valid, "/mounted/write");
        using var response = await server.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var success = await PageProtocolTests.Json(response);
        Assert.Equal("Ada", success.GetProperty("data").GetProperty("name").GetString());
        Assert.Equal("tests-v1", success.GetProperty("assetVersion").GetString());
        Assert.Equal("write", success.GetProperty("mutation").GetString());
        Assert.Equal(1, calls);
        using var rejected = await server.Client.SendAsync(Request(token, Valid, "/mounted/reject"));
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Equal("rejected", (await PageProtocolTests.Json(rejected)).GetProperty("kind").GetString());
        PageProtocolTests.Private(response);
    }

    [Fact]
    public async Task AuthorizationAndIdentityBoundCsrfPrecedeFiltersAndHandler()
    {
        var calls = 0;
        await using var server = await Start(app =>
        {
            app.UseAuthentication(); app.UseAuthorization();
            app.MapMutation<WriteRequest, WriteSuccess, WriteError>("write", "/write", (input, http, ct) =>
            { Interlocked.Increment(ref calls); return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name))); }).RequireAuthorization();
            app.MapMutation<WriteRequest, WriteSuccess, WriteError>("admin", "/admin", (input, http, ct) =>
            { Interlocked.Increment(ref calls); return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name))); }).RequireAuthorization("admin");
        }, services =>
        {
            services.AddAuthentication("mutation-test").AddScheme<AuthenticationSchemeOptions, MutationAuthenticationHandler>("mutation-test", _ => { });
            services.AddAuthorization(options => options.AddPolicy("admin", policy => policy.RequireRole("admin")));
        });
        using var anonymous = await server.Client.SendAsync(Request("missing", Valid));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        PageProtocolTests.Private(anonymous);
        server.Client.DefaultRequestHeaders.Add("X-Test-User", "alice");
        var token = await Token(server.Client);
        using var forbidden = await server.Client.SendAsync(Request(token, Valid, "/admin"));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        server.Client.DefaultRequestHeaders.Remove("X-Test-User");
        server.Client.DefaultRequestHeaders.Add("X-Test-User", "bob");
        using var wrongIdentity = await server.Client.SendAsync(Request(token, Valid));
        Assert.Equal(HttpStatusCode.BadRequest, wrongIdentity.StatusCode);
        Assert.Equal("invalid_csrf", (await PageProtocolTests.Json(wrongIdentity)).GetProperty("code").GetString());
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task BusinessValidationRunsInScopeBeforeApplicationFilter()
    {
        var calls = 0;
        await using var server = await Start(app => app.MapMutation<WriteRequest, WriteSuccess, WriteError>("write", "/write", (input, http, ct) =>
        { Interlocked.Increment(ref calls); return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name))); })
            .AddEndpointFilter(async (context, next) => { Interlocked.Increment(ref calls); return await next(context); }),
            services => services.AddScoped<IMutationValidator<WriteRequest>, RejectingValidator>());
        using var response = await server.Client.SendAsync(Request(await Token(server.Client), Valid));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("/name", (await PageProtocolTests.Json(response)).GetProperty("errors")[0].GetProperty("path").GetString());
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task ApplicationFiltersCannotForgeOutcomeOrInvokeHandlerTwice(bool twice)
    {
        var calls = 0;
        await using var server = await Start(app => app.MapMutation<WriteRequest, WriteSuccess, WriteError>("write", "/write", (input, http, ct) =>
        { Interlocked.Increment(ref calls); return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name))); })
            .AddEndpointFilter(async (context, next) =>
            {
                if (twice) { await next(context); return await next(context); }
                return Results.Ok(new { kind = "success" });
            }));
        using var response = await server.Client.SendAsync(Request(await Token(server.Client), Valid));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(twice ? 1 : 0, calls);
    }

    [Fact]
    public async Task MissingOrMismatchedCatalogFailsClosed()
    {
        var calls = 0;
        await using var server = await Start(app => app.MapMutation<WriteRequest, WriteSuccess, WriteError>("missing-route", "/write", (input, http, ct) =>
        { Interlocked.Increment(ref calls); return ValueTask.FromResult(MutationResult<WriteSuccess, WriteError>.Success(new(input.Name))); }));
        using var response = await server.Client.SendAsync(Request(await Token(server.Client), Valid));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(0, calls);
    }

    internal static Task<PageServer> Start(Action<WebApplication> map, Action<IServiceCollection>? configure = null, string? pathBase = null) =>
        PageServer.Start(configure: builder => configure?.Invoke(builder.Services), map: app => { app.MapShalimarMutationTokenEndpoint(); map(app); }, pathBase: pathBase);

    internal static async Task<string> Token(HttpClient client, string pathBase = "")
    {
        using var response = await client.GetAsync(pathBase + ShalimarMutationProtocol.TokenPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PageProtocolTests.Private(response);
        return (await PageProtocolTests.Json(response)).GetProperty("token").GetString()!;
    }

    internal static HttpRequestMessage Request(string token, string body = Valid, string path = "/write")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, ShalimarMutationProtocol.MediaType) };
        request.Headers.Add("Accept", ShalimarMutationProtocol.MediaType);
        request.Headers.Add(ShalimarProtocol.VersionHeader, "tests-v1");
        request.Headers.Add(ShalimarMutationProtocol.AntiforgeryHeader, token);
        return request;
    }

    private sealed class RejectingValidator : IMutationValidator<WriteRequest>
    {
        public ValueTask<IReadOnlyList<MutationValidationError>> ValidateAsync(WriteRequest request, HttpContext http, CancellationToken token) =>
            ValueTask.FromResult<IReadOnlyList<MutationValidationError>>([new("/name", "reserved", "Name is reserved.")]);
    }
    private sealed class MutationAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var user)) return Task.FromResult(AuthenticateResult.NoResult());
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user.ToString())], Scheme.Name)), Scheme.Name)));
        }
    }
}
