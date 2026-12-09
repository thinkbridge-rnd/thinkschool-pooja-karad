using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace QuotesApi.Tests;

/// <summary>Internal JWTs signed with the test key, for users the app has never seen.</summary>
public static class TestTokens
{
    public const string WriteScope = "quotes.write";

    /// <param name="scope">The "scope" claim; null leaves it out.</param>
    /// <param name="expires">Defaults to five minutes from now.</param>
    public static string Internal(string userId, string? scope = WriteScope, DateTime? expires = null)
    {
        var claims = new Dictionary<string, object> { ["sub"] = userId };
        if (scope is not null)
            claims["scope"] = scope;

        var expiresAt = expires ?? DateTime.UtcNow.AddMinutes(5);

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "QuotesApi",
            Audience = "QuotesApi",
            Claims = claims,
            IssuedAt = expiresAt.AddMinutes(-15),
            NotBefore = expiresAt.AddMinutes(-15),
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSettings.JwtSigningKey)),
                SecurityAlgorithms.HmacSha256)
        });
    }
}
