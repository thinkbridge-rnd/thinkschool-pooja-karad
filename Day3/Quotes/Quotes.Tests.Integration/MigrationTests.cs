using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuotesApi.Data;

namespace Quotes.Tests.Integration;

[Collection(SqlServerCollection.Name)]
public class MigrationTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task Startup_FreshSqlServerDatabase_AppliesEveryMigration()
    {
        // Arrange: building the host runs Program.cs, which calls MigrateAsync().
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();

        // Act
        var applied = await db.Database.GetAppliedMigrationsAsync();
        var pending = await db.Database.GetPendingMigrationsAsync();

        // Assert: the app really talks to SQL Server, using the SQL Server migrations.
        db.Database.ProviderName.Should().Be("Microsoft.EntityFrameworkCore.SqlServer");
        db.Should().BeOfType<SqlServerQuotesDbContext>();
        applied.Should().Equal(db.Database.GetMigrations());
        applied.Should().Contain(name => name.EndsWith("_InitialSqlServer"));
        pending.Should().BeEmpty();
    }
}
