namespace QuotesApi.Services;

public interface IAuthService
{
    /// <summary>
    /// Checks the credentials and issues tokens. Returns null when the email is
    /// unknown or the password is wrong (the caller cannot tell which).
    /// </summary>
    Task<AuthTokens?> LoginAsync(string? email, string? password, CancellationToken cancellationToken);

    /// <summary>
    /// Exchanges a refresh token for a new pair and revokes the old one. Returns null
    /// when the token is unknown, expired, revoked or reused (the caller cannot tell which).
    /// Reuse of an already-rotated token revokes the whole token family.
    /// </summary>
    Task<AuthTokens?> RefreshAsync(string? refreshToken, CancellationToken cancellationToken);

    /// <summary>Revokes the refresh token if it is still active. Never reveals whether it existed.</summary>
    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);
}

/// <param name="ExpiresIn">Lifetime of the access token, in seconds.</param>
public sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresIn);
