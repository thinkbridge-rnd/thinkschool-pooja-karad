using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace QuotesApi.Tests;

// 401 = no valid token (authentication). 403 = valid token, but a policy says no (authorization).
public sealed class AuthorizationPolicyTests : IDisposable
{
    private const string Alice = "user-alice";
    private const string Bob = "user-bob";

    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"quotes-authz-test-{Guid.NewGuid():N}.db");

    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public AuthorizationPolicyTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
            builder.UseSetting("Jwt:SigningKey", TestSettings.JwtSigningKey);
            builder.UseSetting("DemoUser:Email", TestSettings.DemoEmail);
            builder.UseSetting("DemoUser:Password", TestSettings.DemoPassword);
        });
        _client = _factory.CreateClient();
    }

    // ---- Policy 1: can-edit-quotes (claim-based) ----

    [Fact]
    public async Task Create_without_a_token_returns_401()
    {
        var response = await CreateQuoteAsync(token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_with_a_valid_token_but_no_scope_returns_403()
    {
        var response = await CreateQuoteAsync(Token(Alice, scope: null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_with_the_wrong_scope_returns_403()
    {
        var response = await CreateQuoteAsync(Token(Alice, scope: "quotes.read"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_with_quotes_write_scope_returns_201()
    {
        var response = await CreateQuoteAsync(Token(Alice));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- Policy 2: can-delete-own-quote (custom requirement + handler) ----

    [Fact]
    public async Task Deleting_someone_elses_quote_returns_403_and_keeps_it()
    {
        var id = await CreateQuoteIdAsync(Token(Alice));

        var response = await DeleteQuoteAsync(id, Token(Bob));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/quotes/{id}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_your_own_quote_returns_204()
    {
        var id = await CreateQuoteIdAsync(Token(Alice));

        var response = await DeleteQuoteAsync(id, Token(Alice));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/quotes/{id}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_your_own_quote_without_the_scope_returns_403()
    {
        var id = await CreateQuoteIdAsync(Token(Alice));

        var response = await DeleteQuoteAsync(id, Token(Alice, scope: null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_missing_quote_returns_404_not_403()
    {
        var response = await DeleteQuoteAsync(999_999, Token(Bob));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_without_a_token_returns_401()
    {
        var id = await CreateQuoteIdAsync(Token(Alice));

        var response = await DeleteQuoteAsync(id, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();

        // Close pooled connections so SQLite releases the file and its side files.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_dbPath + suffix);
    }

    // An internal JWT signed with the test key. scope: null leaves the claim out.
    private static string Token(string userId, string? scope = "quotes.write")
    {
        var claims = new Dictionary<string, object> { ["sub"] = userId };
        if (scope is not null)
            claims["scope"] = scope;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "QuotesApi",
            Audience = "QuotesApi",
            Claims = claims,
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSettings.JwtSigningKey)),
                SecurityAlgorithms.HmacSha256)
        });
    }

    private Task<HttpResponseMessage> CreateQuoteAsync(string? token) =>
        SendAsync(HttpMethod.Post, "/api/quotes", token,
            JsonContent.Create(new { author = "Ada", text = "Hello" }));

    private async Task<int> CreateQuoteIdAsync(string token)
    {
        var response = await CreateQuoteAsync(token);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private Task<HttpResponseMessage> DeleteQuoteAsync(int id, string? token) =>
        SendAsync(HttpMethod.Delete, $"/api/quotes/{id}", token);

    private Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string? token, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }
}
