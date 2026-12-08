namespace QuotesApi.Models;

/// <summary>
/// A single-use refresh token. Only its SHA-256 hash is stored, so a database
/// leak does not hand out usable tokens. Every token issued from one login shares
/// a FamilyId; when a token is used it is revoked and points to its replacement.
/// </summary>
public class RefreshToken
{
    public int Id { get; private set; }

    public int UserId { get; private set; }

    // Same for every token in one login's rotation chain.
    public Guid FamilyId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime? RevokedAt { get; private set; }

    // Hash of the token that replaced this one (never the raw token).
    public string? ReplacedByTokenHash { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public bool WasReplaced => ReplacedByTokenHash is not null;

    public bool IsExpired(DateTime now) => now >= ExpiresAt;

    public bool IsActive(DateTime now) => !IsRevoked && !IsExpired(now);

    // Used by EF Core when loading from the database.
    private RefreshToken()
    {
    }

    public static RefreshToken Issue(
        int userId, Guid familyId, string tokenHash, DateTime now, DateTime expiresAt) =>
        new()
        {
            UserId = userId,
            FamilyId = familyId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = expiresAt
        };

    // Revoking twice keeps the first time and replacement.
    public void Revoke(DateTime now, string? replacedByTokenHash = null)
    {
        if (IsRevoked)
            return;

        RevokedAt = now;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
