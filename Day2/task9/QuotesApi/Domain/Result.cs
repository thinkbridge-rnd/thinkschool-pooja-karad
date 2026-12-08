namespace QuotesApi.Domain;

/// <summary>
/// Either a value or a domain error. Used where invalid input is expected
/// (user data), so callers handle it without exceptions.
/// </summary>
public sealed record Result<T>(T? Value, string? Error)
{
    public bool IsSuccess => Error is null;

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(string error) => new(default, error);
}
