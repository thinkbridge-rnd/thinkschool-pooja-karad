using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Quotes.Tests.Integration;

/// <summary>
/// Starts one real SQL Server 2022 in Docker before the first test and removes it after the last.
/// Starting a container takes ~15 s, so every test shares this one server, but each test
/// asks for its own new database on it (see <see cref="NewDatabaseConnectionString"/>),
/// so tests still never see each other's data.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    public const string Image = "mcr.microsoft.com/mssql/server:2022-latest";

    private readonly MsSqlContainer _container = new MsSqlBuilder(Image).Build();

    // xUnit calls this once, before any test in the "SqlServer" collection runs.
    public Task InitializeAsync() => _container.StartAsync();

    // xUnit calls this once, after the last test. Removing the container deletes every test database.
    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>
    /// The container's connection string, pointed at a database name no other test uses.
    /// The database does not exist yet: the app's MigrateAsync() creates it at startup.
    /// </summary>
    public string NewDatabaseConnectionString() =>
        new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"quotes_test_{Guid.NewGuid():N}",
        }.ConnectionString;
}

/// <summary>
/// Every test class marked [Collection(SqlServerCollection.Name)] shares one SqlServerFixture.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SqlServer";
}
