using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Services;

namespace Quotes.Tests.Integration;

/// <summary>
/// Boots the real QuotesApi in memory against a real SQL Server (Testcontainers).
/// Only two things differ from production: the database is a fresh one on the test
/// container, and the clock is a FakeClock. Middleware, auth, policies, endpoints,
/// repositories and EF migrations all run for real.
/// Create one per test: each instance gets its own new database.
/// </summary>
public sealed class QuotesApiFactory(SqlServerFixture sqlServer) : WebApplicationFactory<Program>
{
    public const string SigningKey = "integration-test-signing-key-0123456789-abcdef";
    public const string DemoEmail = "demo@quotes.local";
    public const string DemoPassword = "Integration-Passw0rd!";

    // A new, empty database name on the shared container for this test only.
    public string ConnectionString { get; } = sqlServer.NewDatabaseConnectionString();

    // Defaults to real time, so tokens it signs are valid; tests can move it.
    public FakeClock Clock { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");                       // seeds the demo user
        builder.UseSetting("Jwt:SigningKey", SigningKey);            // test values, so CI works
        builder.UseSetting("DemoUser:Email", DemoEmail);
        builder.UseSetting("DemoUser:Password", DemoPassword);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");

        // Use SQL Server with the container's connection string. Program.cs then runs
        // MigrateAsync(), which creates this test's database and applies the SQL Server migrations.
        builder.UseSetting("Database:Provider", "SqlServer");
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);

        builder.ConfigureTestServices(services =>
        {
            // Replace the system clock with a fake one.
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });
    }
}
