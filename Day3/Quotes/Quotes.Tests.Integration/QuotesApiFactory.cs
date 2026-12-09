using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Data;
using QuotesApi.Services;

namespace Quotes.Tests.Integration;

/// <summary>
/// Boots the real QuotesApi in memory. Only two things are replaced:
/// the database (a private in-memory SQLite database) and the clock (a FakeClock).
/// Middleware, auth, policies, endpoints, repositories and EF migrations stay real.
/// Create one per test: each instance has its own database, so tests never share state.
/// </summary>
public sealed class QuotesApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "integration-test-signing-key-0123456789-abcdef";
    public const string DemoEmail = "demo@quotes.local";
    public const string DemoPassword = "Integration-Passw0rd!";

    // A uniquely named, shared-cache in-memory database. It exists while at least one
    // connection to it is open, so the factory keeps this one open for its lifetime.
    private readonly string _connectionString =
        $"Data Source=quotes-test-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";

    private readonly SqliteConnection _keepAlive;

    public QuotesApiFactory()
    {
        _keepAlive = new SqliteConnection(_connectionString);
        _keepAlive.Open();
    }

    // Defaults to real time, so tokens it signs are valid; tests can move it.
    public FakeClock Clock { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development: the startup code seeds the demo user, which the login tests use.
        builder.UseEnvironment("Development");

        // Test values instead of user-secrets, so the tests also run in CI.
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("DemoUser:Email", DemoEmail);
        builder.UseSetting("DemoUser:Password", DemoPassword);

        // Keep test output readable: only warnings and errors from the app.
        builder.UseSetting("Logging:LogLevel:Default", "Warning");

        builder.ConfigureTestServices(services =>
        {
            // Replace the app's DbContext registration (quotes.db). EF Core 9+ keeps the
            // original UseSqlite(...) in IDbContextOptionsConfiguration, so remove both.
            services.RemoveAll<DbContextOptions<QuotesDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<QuotesDbContext>>();
            services.AddDbContext<QuotesDbContext>(options => options.UseSqlite(_connectionString));

            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // Closing the last connection deletes the in-memory database.
        if (disposing)
            _keepAlive.Dispose();
    }
}
