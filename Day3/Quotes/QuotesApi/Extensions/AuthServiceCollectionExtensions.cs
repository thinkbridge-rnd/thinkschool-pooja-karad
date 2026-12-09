using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using QuotesApi.Options;
using QuotesApi.Services;

namespace QuotesApi.Extensions;

public static class AuthSchemes
{
    // Our own tokens, issued by /api/auth/login, for internal callers.
    public const string Internal = JwtBearerDefaults.AuthenticationScheme;

    // Access tokens issued by Microsoft Entra ID, for SPA users.
    public const string Entra = "Entra";

    // Default scheme: reads the token's issuer and forwards to Internal or Entra.
    public const string Selector = "InternalOrEntra";
}

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddJwtAuth(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Fail at startup, not on the first request, if the JWT settings are missing or weak.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Encoding.UTF8.GetByteCount(options.SigningKey) >= JwtOptions.MinKeyBytes,
                $"Jwt:SigningKey must be at least {JwtOptions.MinKeyBytes} bytes (256 bits).")
            .ValidateOnStart();

        services.AddOptions<EntraOptions>()
            .Bind(configuration.GetSection(EntraOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddAuthentication(AuthSchemes.Selector)
            .AddPolicyScheme(AuthSchemes.Selector, "Internal or Entra JWT", options =>
            {
                options.ForwardDefaultSelector = context =>
                {
                    var entra = context.RequestServices.GetRequiredService<IOptions<EntraOptions>>().Value;
                    return SelectScheme(context.Request.Headers.Authorization, entra.Authority);
                };
            })
            .AddJwtBearer(AuthSchemes.Internal)
            .AddJwtBearer(AuthSchemes.Entra);

        // Configure the internal bearer handler from IOptions<JwtOptions>, so it uses the
        // same validated settings that AuthService signs with.
        services.AddOptions<JwtBearerOptions>(AuthSchemes.Internal)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Keep claim names as issued ("sub", "email") instead of mapping them.
                bearer.MapInboundClaims = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    // The default is 5 minutes, which would still accept recently expired tokens.
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        // Entra: Authority points the handler at the tenant's OpenID metadata, from which it
        // downloads (and caches) Microsoft's public signing keys. No secret is stored here.
        services.AddOptions<JwtBearerOptions>(AuthSchemes.Entra)
            .Configure<IOptions<EntraOptions>>((bearer, entraOptions) =>
            {
                var entra = entraOptions.Value;

                bearer.Authority = entra.Authority;
                bearer.MapInboundClaims = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = entra.Authority,
                    ValidateAudience = true,
                    // v2 tokens use the client ID as "aud"; accept the App ID URI too.
                    ValidAudiences = [entra.ClientId, entra.Audience],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                // Runs only after the token's signature, issuer, audience and lifetime pass.
                bearer.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        AddInternalScopes(context.Principal);
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization();

        // Scoped: uses the request's DbContext.
        services.AddScoped<IAuthService, AuthService>();

        return services;
    }

    // Entra delegated scope (in "scp") → the internal permission the policies check (in "scope").
    private static readonly Dictionary<string, string> EntraScopeMap = new(StringComparer.Ordinal)
    {
        ["Quotes.ReadWrite"] = "quotes.write"
    };

    /// <summary>
    /// Entra puts delegated scopes in one space-separated "scp" claim, while internal
    /// tokens use "scope". Adding the matching "scope" claims lets one set of policies
    /// (RequireClaim("scope", ...)) serve both kinds of caller.
    /// </summary>
    public static void AddInternalScopes(ClaimsPrincipal? principal)
    {
        if (principal?.Identity is not ClaimsIdentity identity)
            return;

        var granted = identity.FindFirst("scp")?.Value
            .Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];

        foreach (var entraScope in granted)
        {
            if (EntraScopeMap.TryGetValue(entraScope, out var scope) && !identity.HasClaim("scope", scope))
                identity.AddClaim(new Claim("scope", scope));
        }
    }

    /// <summary>
    /// Picks the scheme for a request from the token's "iss" claim. The token is only
    /// read here, not trusted: the chosen scheme still validates its signature, issuer,
    /// audience and lifetime, so a forged "iss" just fails that scheme's checks.
    /// </summary>
    public static string SelectScheme(string? authorizationHeader, string entraIssuer)
    {
        const string prefix = "Bearer ";

        if (authorizationHeader is null
            || !authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return AuthSchemes.Internal;

        var token = authorizationHeader[prefix.Length..].Trim();
        var handler = new JsonWebTokenHandler();

        if (!handler.CanReadToken(token))
            return AuthSchemes.Internal;

        try
        {
            return string.Equals(handler.ReadJsonWebToken(token).Issuer, entraIssuer, StringComparison.Ordinal)
                ? AuthSchemes.Entra
                : AuthSchemes.Internal;
        }
        catch (Exception exception) when (exception is ArgumentException or SecurityTokenMalformedException)
        {
            // Malformed token: let the internal scheme reject it with a normal 401.
            return AuthSchemes.Internal;
        }
    }
}
