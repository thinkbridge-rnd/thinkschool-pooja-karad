using System.Text.Json.Serialization;
using QuotesApi.Services;

namespace QuotesApi.Extensions;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // POST: Log in and receive tokens
        app.MapPost("/api/auth/login", async (
            LoginRequest request,
            IAuthService auth,
            CancellationToken cancellationToken) =>
        {
            var tokens = await auth.LoginAsync(
                request.Email, request.Password, cancellationToken);

            // Same response for an unknown email and a wrong password.
            return tokens is null
                ? Results.Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Invalid email or password.")
                : Results.Ok(new LoginResponse(
                    tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresIn));
        })
        .AllowAnonymous();

        return app;
    }
}

public record LoginRequest(string? Email, string? Password);

public record LoginResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("refresh_token")] string RefreshToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);
