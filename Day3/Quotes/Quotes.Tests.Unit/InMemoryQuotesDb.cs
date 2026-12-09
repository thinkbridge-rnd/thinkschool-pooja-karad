using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;

namespace Quotes.Tests.Unit;

/// <summary>
/// A fresh SQLite database that lives only in memory, for services that use
/// QuotesDbContext directly. Tests create one explicitly and dispose it at the end.
/// </summary>
public sealed class InMemoryQuotesDb : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    private InMemoryQuotesDb(SqliteConnection connection, QuotesDbContext context)
    {
        _connection = connection;
        Context = context;
    }

    public QuotesDbContext Context { get; }

    public static async Task<InMemoryQuotesDb> CreateAsync()
    {
        // The database exists while this connection stays open.
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var context = new QuotesDbContext(
            new DbContextOptionsBuilder<QuotesDbContext>().UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();

        return new InMemoryQuotesDb(connection, context);
    }

    public async ValueTask DisposeAsync()
    {
        await Context.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
