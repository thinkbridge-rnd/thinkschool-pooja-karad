using System.ComponentModel.DataAnnotations;

namespace QuotesApi.Options;

/// <summary>
/// Settings for issuing and validating JWTs, bound from the "Jwt" configuration section.
/// SigningKey never lives in appsettings.json: use user-secrets locally and
/// environment variables or a secret store elsewhere.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    // HS256 needs a key of at least 256 bits.
    public const int MinKeyBytes = 32;

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    [Required]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 90)]
    public int RefreshTokenDays { get; set; } = 7;
}
