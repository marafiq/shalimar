using System.Buffers;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Shalimar;

internal sealed class MutationRuntime
{
    private readonly ShalimarMutationOptions _limits;
    private readonly JsonSerializerOptions _json;
    private readonly Lazy<IReadOnlyDictionary<string, MutationContract>> _catalog;
    public MutationRuntime(IHostEnvironment environment, IOptions<ShalimarMutationOptions> options)
    {
        _limits = options.Value;
        _json = ShalimarMutationProtocol.CreateInputOptions(_limits.MaximumJsonDepth);
        _catalog = new(() => LoadCatalog(environment.ApplicationName));
    }

    private static IReadOnlyDictionary<string, MutationContract> LoadCatalog(string applicationName)
    {
        var assembly = Assembly.Load(new AssemblyName(applicationName));
        var attribute = assembly.GetCustomAttribute<MutationCatalogAttribute>()
            ?? throw new InvalidOperationException("Shalimar mutation catalog is missing. Build the application with its contract compiler.");
        if (Activator.CreateInstance(attribute.CatalogType) is not IMutationCatalog catalog)
            throw new InvalidOperationException("Shalimar mutation catalog is invalid.");
        var contracts = catalog.Contracts.ToArray();
        if (contracts.GroupBy(contract => contract.OperationName, StringComparer.Ordinal).Any(group => group.Count() != 1))
            throw new InvalidOperationException("Shalimar mutation catalog has duplicate operation names.");
        return contracts.ToDictionary(contract => contract.OperationName, StringComparer.Ordinal);
    }

    internal async ValueTask<PreparedMutation<TRequest>> Prepare<TRequest, TSuccess, TError>(HttpContext http, string name)
    {
        var token = http.RequestAborted;
        token.ThrowIfCancellationRequested();
        var version = http.RequestServices.GetRequiredService<ShalimarAssets>().Snapshot.Version;
        PreparedMutation<TRequest> Invalid(int status, string code) => new(default, version, ShalimarMutationProtocol.Invalid(name, version, status, code));
        if (!HttpMethods.IsPost(http.Request.Method))
        {
            http.Response.Headers.Allow = "POST";
            return Invalid(405, "unsupported_method");
        }
        if (!ShalimarMutationProtocol.Accepts(http.Request)) return Invalid(406, "unsupported_protocol");
        if (!http.Request.Headers.TryGetValue(ShalimarProtocol.VersionHeader, out var supplied) || supplied.Count != 1 || string.IsNullOrEmpty(supplied[0]))
            return Invalid(400, "missing_version");
        if (!string.Equals(supplied[0], version, StringComparison.Ordinal))
            return new(default, version, new MutationJsonResult<ShalimarMutationProtocol.IncompatibleEnvelope>(409, new(name, version)));
        var endpoint = http.GetEndpoint() as RouteEndpoint;
        _catalog.Value.TryGetValue(name, out var contract);
        if (contract == null || contract.Route != endpoint?.RoutePattern.RawText || contract.RequestType != typeof(TRequest) ||
            contract.SuccessType != typeof(TSuccess) || contract.ErrorType != typeof(TError))
            throw new InvalidOperationException("Shalimar mutation endpoint does not match its generated catalog.");
        if (!http.Request.Headers.TryGetValue(ShalimarMutationProtocol.AntiforgeryHeader, out var csrf) || csrf.Count != 1 || string.IsNullOrEmpty(csrf[0]))
            return Invalid(400, "invalid_csrf");
        try { await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http); }
        catch (AntiforgeryValidationException) { return Invalid(400, "invalid_csrf"); }
        token.ThrowIfCancellationRequested();
        if (!ShalimarMutationProtocol.HasContentType(http.Request)) return Invalid(415, "unsupported_content_type");
        if (http.Request.ContentLength > _limits.MaximumBodyBytes) return Invalid(413, "body_too_large");
        using var bytes = new MemoryStream();
        var rented = ArrayPool<byte>.Shared.Rent(16384);
        try
        {
            while (true)
            {
                var count = await http.Request.Body.ReadAsync(rented.AsMemory(0, Math.Min(rented.Length, _limits.MaximumBodyBytes - (int)bytes.Length + 1)), token);
                if (count == 0) break;
                if (bytes.Length + count > _limits.MaximumBodyBytes) return Invalid(413, "body_too_large");
                bytes.Write(rented, 0, count);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(rented); }
        JsonDocument document;
        try { document = JsonDocument.Parse(bytes.GetBuffer().AsMemory(0, (int)bytes.Length), new JsonDocumentOptions { MaxDepth = _limits.MaximumJsonDepth, AllowDuplicateProperties = false }); }
        catch (JsonException) { return Invalid(400, "malformed_json"); }
        using (document)
        {
            token.ThrowIfCancellationRequested();
            var errors = contract.Input.ValidateParsed(document.RootElement, token);
            if (errors.Count > 0) return new(default, version, new MutationJsonResult<ShalimarMutationProtocol.ValidationEnvelope>(422, new(name, version, errors)));
            TRequest? request;
            try { request = document.RootElement.Deserialize<TRequest>(_json); }
            catch (JsonException exception)
            {
                var path = MutationBindingPath.Resolve(document.RootElement, exception.Path, token);
                MutationValidationError[] bindingErrors = [new(path, "conversion", "Enter a value in the required format and range.")];
                return new(default, version, new MutationJsonResult<ShalimarMutationProtocol.ValidationEnvelope>(422, new(name, version, bindingErrors)));
            }
            if (request == null) return Invalid(400, "invalid_request");
            token.ThrowIfCancellationRequested();
            if (http.RequestServices.GetService<IMutationValidator<TRequest>>() is { } validator)
            {
                errors = await validator.ValidateAsync(request, http, token)
                    ?? throw new InvalidOperationException("Mutation validators must return an error list.");
                token.ThrowIfCancellationRequested();
                if (errors.Count > 0) return new(default, version, new MutationJsonResult<ShalimarMutationProtocol.ValidationEnvelope>(422, new(name, version, errors)));
            }
            return new(request, version, null);
        }
    }
}

internal sealed record PreparedMutation<T>(T? Request, string Version, IResult? Failure);
