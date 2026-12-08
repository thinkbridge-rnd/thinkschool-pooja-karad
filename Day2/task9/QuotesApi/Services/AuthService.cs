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
/// Verifies credentials with BCrypt and issues an HS256 access token plus a refresh token.
/// </summary>
public sealed class AuthService : IAuthService
{
    // Hash of a random password. Unknown emails are checked against it, so they take
    // as long as a wrong password and response time does not reveal which emails exist.
    private static readonly string DummyHash =
        BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString());

    private static readonly JsonWebTokenHandler TokenHandler = new();

    private readonly QuotesDbContext _db;
    private readonly JwtOptions _jwt;
    private readonly IClock _clock;

    public AuthService(QuotesDbContext db, IOptions<JwtOptions> jwtOptions, IClock clock)
    {
        _db = db;
        _jwt = jwtOptions.Value;
        _clock = clock;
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

        var now = _clock.UtcNow;
        var expires = now.AddMinutes(_jwt.AccessTokenMinutes);

        var accessToken = TokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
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

        _db.RefreshTokens.Add(new RefreshToken(
            user.Id,
            Sha256(refreshToken),
            now.UtcDateTime,
            now.AddDays(_jwt.RefreshTokenDays).UtcDateTime));

        await _db.SaveChangesAsync(cancellationToken);

        return new AuthTokens(
            accessToken,
            refreshToken,
            (int)(expires - now).TotalSeconds);
    }

    private static string Sha256(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
