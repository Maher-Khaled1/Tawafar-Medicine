namespace Tawafar_v1.Services;

/// <summary>
/// Represents the outcome of a service operation with an optional error message.
/// </summary>
public sealed record ServiceResult(bool Succeeded, string? ErrorMessage = null)
{
    public static ServiceResult Success() => new(true);
    public static ServiceResult Failure(string errorMessage) => new(false, errorMessage);
}

/// <summary>
/// Represents the outcome of a service operation returning a payload on success.
/// </summary>
public sealed record ServiceResult<T>(bool Succeeded, string? ErrorMessage, T? Data)
{
    public static ServiceResult<T> Success(T data) => new(true, null, data);
    public static ServiceResult<T> Failure(string errorMessage) => new(false, errorMessage, default);
}
