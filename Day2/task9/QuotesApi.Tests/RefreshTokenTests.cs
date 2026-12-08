using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Services;

namespace QuotesApi.Tests;

public sealed class RefreshTokenTests : IDisposable
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"quotes-refresh-test-{Guid.NewGuid():N}.db");

    private readonly LogCollector _logs = new();
    private readonly WebApplicationFactory<Program> _factory;

    public RefreshTokenTests()
    {
        // The test host runs as Development, so the demo user is seeded from these settings.
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
            builder.UseSetting("Jwt:SigningKey", TestSettings.JwtSigningKey);
            builder.UseSetting("DemoUser:Email", TestSettings.DemoEmail);
            builder.UseSetting("DemoUser:Password", TestSettings.DemoPassword);
            builder.ConfigureLogging(logging => logging.AddProvider(_logs));
        });
    }

    [Fact]
    public async Task Refresh_returns_a_new_pair_and_revokes_the_old_token()
    {
        var client = _factory.CreateClient();
        var r1 = await LoginAsync(client);

        var response = await RefreshAsync(client, r1);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var r2 = body.GetProperty("refresh_token").GetString()!;
        Assert.NotEqual(r1, r2);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("access_token").GetString()));

        var old = await FindTokenAsync(r1);
        Assert.NotNull(old.RevokedAt);
        Assert.Equal(Sha256(r2), old.ReplacedByTokenHash);
    }

    [Fact]
    public async Task Reusing_a_rotated_token_revokes_the_whole_chain()
    {
        var client = _factory.CreateClient();
        var r1 = await LoginAsync(client);
        var r2 = await RefreshOkAsync(client, r1);
        var r3 = await RefreshOkAsync(client, r2);

        // An attacker replays the stolen, already-rotated R1.
        var reuse = await RefreshAsync(client, r1);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);

        // The chain is dead: even the newest token no longer works.
        var newest = await RefreshAsync(client, r3);
        Assert.Equal(HttpStatusCode.Unauthorized, newest.StatusCode);

        // Every token in the family is revoked in the database...
        var family = await TokensInFamilyOfAsync(r1);
        Assert.Equal(3, family.Count);
        Assert.All(family, token => Assert.NotNull(token.RevokedAt));

        // ...and the reuse was logged as a security event.
        Assert.Contains(_logs.Entries, entry =>
            entry.EventId == AuthService.RefreshTokenReuseEvent.Id &&
            entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Reuse_in_one_login_does_not_affect_another_login()
    {
        var client = _factory.CreateClient();
        var phone = await LoginAsync(client);
        var laptop = await LoginAsync(client);

        await RefreshOkAsync(client, phone);
        await RefreshAsync(client, phone); // reuse: kills the phone's chain only

        var response = await RefreshAsync(client, laptop);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var client = _factory.CreateClient();
        var r1 = await LoginAsync(client);

        var logout = await client.PostAsJsonAsync("/api/auth/logout", new { refresh_token = r1 });
        var refresh = await RefreshAsync(client, r1);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Logout_with_an_unknown_token_still_returns_204()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync(
            "/api/auth/logout", new { refresh_token = "not-a-real-token" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        // Log in with a clock 8 days back: the 7-day refresh token expired yesterday.
        var pastFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IClock>();
                services.AddSingleton<IClock>(new FakeClock(DateTimeOffset.UtcNow.AddDays(-8)));
            }));
        var expired = await LoginAsync(pastFactory.CreateClient());

        var response = await RefreshAsync(_factory.CreateClient(), expired);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();

        // Close pooled connections so SQLite releases the file and its side files.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_dbPath + suffix);
    }

    // ---- Helpers ----

    private static async Task<string> LoginAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = TestSettings.DemoEmail, password = TestSettings.DemoPassword });

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("refresh_token").GetString()!;
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/api/auth/refresh", new { refresh_token = refreshToken });

    private static async Task<string> RefreshOkAsync(HttpClient client, string refreshToken)
    {
        var response = await RefreshAsync(client, refreshToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("refresh_token").GetString()!;
    }

    private async Task<RefreshToken> FindTokenAsync(string refreshToken)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();
        var hash = Sha256(refreshToken);

        return await db.RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == hash);
    }

    private async Task<List<RefreshToken>> TokensInFamilyOfAsync(string refreshToken)
    {
        var familyId = (await FindTokenAsync(refreshToken)).FamilyId;

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();

        return await db.RefreshTokens.AsNoTracking()
            .Where(t => t.FamilyId == familyId)
            .ToListAsync();
    }

    private static string Sha256(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>Collects log entries in memory so tests can assert on security events.</summary>
    private sealed class LogCollector : ILoggerProvider
    {
        public ConcurrentQueue<(LogLevel Level, int EventId, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Collector(Entries);

        public void Dispose()
        {
        }

        private sealed class Collector(
            ConcurrentQueue<(LogLevel Level, int EventId, string Message)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                entries.Enqueue((logLevel, eventId.Id, formatter(state, exception)));
        }
    }
}
