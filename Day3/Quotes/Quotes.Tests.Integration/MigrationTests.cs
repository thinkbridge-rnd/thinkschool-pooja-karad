using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuotesApi.Data;

namespace Quotes.Tests.Integration;

public class MigrationTests
{
    [Fact]
    public async Task Startup_FreshDatabase_AppliesEveryMigration()
    {
        // Arrange: building the host runs Program.cs, which calls MigrateAsync().
        await using var factory = new QuotesApiFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuotesDbContext>();

        // Act
        var applied = await db.Database.GetAppliedMigrationsAsync();
        var pending = await db.Database.GetPendingMigrationsAsync();

        // Assert
        applied.Should().Equal(db.Database.GetMigrations());
        applied.Should().Contain(name => name.EndsWith("_InitialCreate"))
            .And.Contain(name => name.EndsWith("_AddQuoteOwner"));
        pending.Should().BeEmpty();
    }
}
