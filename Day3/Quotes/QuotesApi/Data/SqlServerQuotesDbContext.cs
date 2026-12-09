using Microsoft.EntityFrameworkCore;

namespace QuotesApi.Data;

/// <summary>
/// The same model as <see cref="QuotesDbContext"/>, used when Database:Provider is SqlServer.
/// It exists only so SQL Server gets its own migrations (Migrations/SqlServer): the SQLite
/// migrations use SQLite column types and cannot run on SQL Server.
/// The app still asks DI for QuotesDbContext, so no other code changes.
/// </summary>
public sealed class SqlServerQuotesDbContext(DbContextOptions<SqlServerQuotesDbContext> options)
    : QuotesDbContext(options);
