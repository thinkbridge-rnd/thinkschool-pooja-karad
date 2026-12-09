using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Options;

namespace QuotesApi.Services;

/// <summary>
/// Verifies credentials with BCrypt and issues an HS256 access token plus a
/// single-use refresh token that is rotated on every refresh.
/// </summary>
public sealed class AuthService : IAuthService
{
    // Security event: a refresh token was used after it had already been rotated.
    public static readonly EventId RefreshTokenReuseEvent = new(4001, "RefreshTokenReuse");

    // Hash of a random password. Unknown emails are checked against it, so they take
    // as long as a wrong password and response time does not reveal which emails exist.
    private static readonly string DummyHash =
        BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString());

    private static readonly JsonWebTokenHandler TokenHandler = new();

    private readonly QuotesDbContext _db;
    private readonly JwtOptions _jwt;
    private readonly IClock _clock;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        QuotesDbContext db,
        IOptions<JwtOptions> jwtOptions,
        IClock clock,
        ILogger<AuthService> logger)
    {
        _db = db;
        _jwt = jwtOptions.Value;
        _clock = clock;
        _logger = logger;
    }

    public async Task<AuthTokens?> LoginAsync(
        string? email, string? password, CancellationToken cancellationToken)
    {
        var normalizedEmail = User.NormalizeEmail(email);

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        var passwordIsValid = BCrypt.Net.BCrypt.Verify(
            password ?? string.Empty, user?.PasswordHash ?? DummyHash);

        if (user is null || !passwordIsValid)
            return null;

        // Each login starts a new token family (rotation chain).
        var (tokens, _) = IssueTokens(user, Guid.NewGuid(), _clock.UtcNow);

        await _db.SaveChangesAsync(cancellationToken);

        return tokens;
    }

    public async Task<AuthTokens?> RefreshAsync(
        string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
            return null;

        var tokenHash = Sha256(refreshToken);

        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (stored is null)
            return null;

        var now = _clock.UtcNow;

        // Already rotated: a legitimate client only holds the newest token, so this
        // copy has leaked. Kill the whole chain and force a new login.
        if (stored.WasReplaced)
        {
            await RevokeFamilyAsync(
                stored.UserId, stored.FamilyId, now, "an already-rotated token was presented",
                cancellationToken);
            return null;
        }

        // Logged out, revoked with its family, or expired.
        if (!stored.IsActive(now.UtcDateTime))
            return null;

        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == stored.UserId, cancellationToken);

        if (user is null)
            return null;

        var (tokens, newTokenHash) = IssueTokens(user, stored.FamilyId, now);

        stored.Revoke(now.UtcDateTime, replacedByTokenHash: newTokenHash);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request rotated this token at the same moment: the same token
            // was used twice, which is reuse.
            _db.ChangeTracker.Clear();
            await RevokeFamilyAsync(
                stored.UserId, stored.FamilyId, now, "the same token was refreshed twice at once",
                cancellationToken);
            return null;
        }

        return tokens;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
            return;

        var tokenHash = Sha256(refreshToken);

        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        var now = _clock.UtcNow.UtcDateTime;

        if (stored is null || !stored.IsActive(now))
            return;

        stored.Revoke(now);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Revoked by another request in the meantime: the result is the same.
        }
    }

    // Creates an access token and a new refresh token in the given family. The refresh
    // token is added to the context; the caller saves.
    private (AuthTokens Tokens, string RefreshTokenHash) IssueTokens(
        User user, Guid familyId, DateTimeOffset now)
    {
        var expires = now.AddMinutes(_jwt.AccessTokenMinutes);

        var accessToken = TokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                // Permission checked by the "can-edit-quotes" policy.
                new Claim("scope", "quotes.write")
            ]),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey)),
                SecurityAlgorithms.HmacSha256)
        });

        // The client gets the token; the database keeps only its hash.
        var refreshToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        var refreshTokenHash = Sha256(refreshToken);

        _db.RefreshTokens.Add(RefreshToken.Issue(
            user.Id,
            familyId,
            refreshTokenHash,
            now.UtcDateTime,
            now.AddDays(_jwt.RefreshTokenDays).UtcDateTime));

        var tokens = new AuthTokens(
            accessToken,
            refreshToken,
            (int)(expires - now).TotalSeconds);

        return (tokens, refreshTokenHash);
    }

    private async Task RevokeFamilyAsync(
        int userId, Guid familyId, DateTimeOffset now, string reason,
        CancellationToken cancellationToken)
    {
        var revokedAt = now.UtcDateTime;

        var revokedCount = await _db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.RevokedAt, revokedAt),
                cancellationToken);

        // Security event. Never log the token itself.
        _logger.LogWarning(
            RefreshTokenReuseEvent,
            "Security: refresh token reuse detected ({Reason}). Revoked {RevokedCount} token(s) in family {FamilyId} for user {UserId}; the user must log in again.",
            reason, revokedCount, familyId, userId);
    }

    private static string Sha256(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
