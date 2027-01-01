using Microsoft.AspNetCore.Http;

namespace Shalimar;

/// <summary>A closed, typed mutation outcome. Rejection is not a transport retry instruction.</summary>
public sealed class MutationResult<TSuccess, TError>
{
    internal bool IsSuccess { get; }
    internal TSuccess? Data { get; }
    internal TError? Error { get; }
    private MutationResult(bool success, TSuccess? data, TError? error) => (IsSuccess, Data, Error) = (success, data, error);
    public static MutationResult<TSuccess, TError> Success(TSuccess data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new(true, data, default);
    }
    public static MutationResult<TSuccess, TError> Rejected(TError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(false, default, error);
    }
}

/// <summary>A validation error. Path is an RFC 6901 JSON Pointer; empty identifies the root.</summary>
public sealed record MutationValidationError(string Path, string Code, string Message);

/// <summary>Optional scoped business validation, after mandatory generated structural validation.</summary>
public interface IMutationValidator<TRequest>
{
    ValueTask<IReadOnlyList<MutationValidationError>> ValidateAsync(TRequest request, HttpContext http, CancellationToken cancellationToken);
}

/// <summary>Resource limits independent from ambient ASP.NET JSON settings.</summary>
public sealed class ShalimarMutationOptions
{
    public int MaximumBodyBytes { get; set; } = 1024 * 1024;
    public int MaximumJsonDepth { get; set; } = 64;
}

internal sealed record ShalimarMutationMetadata(string Name, string Pattern, Type RequestType, Type SuccessType, Type ErrorType);
internal sealed record ShalimarMutationTokenMetadata;
