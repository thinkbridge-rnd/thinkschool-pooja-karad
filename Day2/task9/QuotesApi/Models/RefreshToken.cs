namespace QuotesApi.Models;

/// <summary>
/// A refresh token issued at login. Only its SHA-256 hash is stored, so a
/// database leak does not hand out usable tokens.
/// </summary>
public class RefreshToken
{
    public int Id { get; private set; }

    public int UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    // Used by EF Core when loading from the database.
    private RefreshToken()
    {
    }

    public RefreshToken(int userId, string tokenHash, DateTime createdAt, DateTime expiresAt)
    {
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }
}
