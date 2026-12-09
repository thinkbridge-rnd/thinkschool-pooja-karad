using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Quotes.Tests.Integration;

/// <summary>
/// Small, explicit helpers for steps many tests repeat. They only send real HTTP
/// requests to the test host; tests call them visibly in their Arrange step.
/// </summary>
public static class Api
{
    public sealed record Tokens(string AccessToken, string RefreshToken);

    // Logs in as the seeded demo user through the real /api/auth/login endpoint.
    public static async Task<Tokens> LoginAsDemoUserAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { email = QuotesApiFactory.DemoEmail, password = QuotesApiFactory.DemoPassword });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new Tokens(
            body.GetProperty("access_token").GetString()!,
            body.GetProperty("refresh_token").GetString()!);
    }

    // A valid internal token for another user (the app has only one seeded user).
    // Signed with the test host's key, so the real JWT validation accepts it.
    public static string TokenForOtherUser(string userId) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "QuotesApi",
            Audience = "QuotesApi",
            Claims = new Dictionary<string, object> { ["sub"] = userId, ["scope"] = "quotes.write" },
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(QuotesApiFactory.SigningKey)),
                SecurityAlgorithms.HmacSha256)
        });

    public static HttpRequestMessage Request(
        HttpMethod method, string url, string? accessToken = null, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (accessToken is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    // Creates a quote through POST /api/quotes and returns its id.
    public static async Task<int> CreateQuoteAsync(HttpClient client, string accessToken, string text = "Luck is preparation.")
    {
        var response = await client.SendAsync(
            Request(HttpMethod.Post, "/api/quotes", accessToken, new { author = "Seneca", text }));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    // Creates a collection through POST /api/collections and returns its id.
    public static async Task<int> CreateCollectionAsync(HttpClient client, string accessToken)
    {
        var response = await client.SendAsync(
            Request(HttpMethod.Post, "/api/collections", accessToken, new { name = "Favourites" }));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }
}
