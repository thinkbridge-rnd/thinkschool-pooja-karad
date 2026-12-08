namespace QuotesApi.Services;

public interface IAuthService
{
    /// <summary>
    /// Checks the credentials and issues tokens. Returns null when the email is
    /// unknown or the password is wrong (the caller cannot tell which).
    /// </summary>
    Task<AuthTokens?> LoginAsync(string? email, string? password, CancellationToken cancellationToken);
}

/// <param name="ExpiresIn">Lifetime of the access token, in seconds.</param>
public sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresIn);
