using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Services;

namespace QuotesApi.Tests;

public sealed class AuthTests : IDisposable
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"quotes-auth-test-{Guid.NewGuid():N}.db");

    private readonly WebApplicationFactory<Program> _factory;

    public AuthTests()
    {
        // The test host runs as Development, so the demo user is seeded from these settings.
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
            builder.UseSetting("Jwt:SigningKey", TestSettings.JwtSigningKey);
            builder.UseSetting("DemoUser:Email", TestSettings.DemoEmail);
            builder.UseSetting("DemoUser:Password", TestSettings.DemoPassword);
        });
    }

    [Fact]
    public async Task Post_without_a_token_returns_401()
    {
        var response = await PostQuoteAsync(_factory.CreateClient(), token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_a_wrong_password_returns_401()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync(
            "/api/auth/login", new { email = TestSettings.DemoEmail, password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_returns_tokens_and_a_valid_token_can_create_a_quote()
    {
        var client = _factory.CreateClient();

        var login = await LoginAsync(client);

        Assert.False(string.IsNullOrEmpty(login.GetProperty("refresh_token").GetString()));
        Assert.Equal(15 * 60, login.GetProperty("expires_in").GetInt32());

        var response = await PostQuoteAsync(client, login.GetProperty("access_token").GetString());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Get_stays_open_without_a_token()
    {
        var response = await _factory.CreateClient().GetAsync("/api/quotes?page=1&size=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_returns_401_with_invalid_token_header()
    {
        // Mint the token with a clock one hour in the past: with a 15-minute lifetime,
        // it expired 45 minutes ago.
        var pastFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IClock>();
                services.AddSingleton<IClock>(new FakeClock(DateTimeOffset.UtcNow.AddHours(-1)));
            }));

        var login = await LoginAsync(pastFactory.CreateClient());
        var expiredToken = login.GetProperty("access_token").GetString();

        var response = await PostQuoteAsync(_factory.CreateClient(), expiredToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var header = response.Headers.WwwAuthenticate.ToString();
        Assert.Contains("Bearer", header);
        Assert.Contains("error=\"invalid_token\"", header);
        Assert.Contains("The token expired", header);
    }

    public void Dispose()
    {
        _factory.Dispose();

        // Close pooled connections so SQLite releases the file and its side files.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_dbPath + suffix);
    }

    private static async Task<JsonElement> LoginAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = TestSettings.DemoEmail, password = TestSettings.DemoPassword });

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> PostQuoteAsync(HttpClient client, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/quotes")
        {
            Content = JsonContent.Create(new { author = "Ada", text = "Hello" })
        };

        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client.SendAsync(request);
    }
}
