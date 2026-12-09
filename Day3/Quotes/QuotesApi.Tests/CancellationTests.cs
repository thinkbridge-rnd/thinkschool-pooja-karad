using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using QuotesApi.Domain;
using QuotesApi.Middleware;
using QuotesApi.Repositories;

namespace QuotesApi.Tests;

public sealed class CancellationTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"quotes-test-{Guid.NewGuid():N}.db");

    private readonly SlowCollectionRepository _repository = new();
    private readonly WebApplicationFactory<Program> _factory;

    public CancellationTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            // Startup migrations run against a throwaway database, never quotes.db.
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");

            // The app refuses to start without a JWT signing key.
            builder.UseSetting("Jwt:SigningKey", TestSettings.JwtSigningKey);

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICollectionRepository>();
                services.AddSingleton<ICollectionRepository>(_repository);
            });
        });
    }

    [Fact]
    public async Task Cancelling_mid_request_stops_the_add_item_operation()
    {
        var client = _factory.CreateClient();
        // The endpoint needs the quotes.write scope and the collection's owner ("user-1").
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", TestTokens.Internal("user-1"));
        using var cts = new CancellationTokenSource();

        var call = client.PostAsJsonAsync(
            "/api/collections/1/items", new { quoteId = 1 }, cts.Token);

        // Wait until the server is inside the repository call...
        await _repository.Started.Task.WaitAsync(Timeout);

        // ...then the client gives up.
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);

        // The request's token reached the repository and cancelled its Task.Delay,
        await _repository.Cancelled.Task.WaitAsync(Timeout);

        // and the operation never completed: nothing was saved.
        Assert.False(_repository.Saved);
    }

    [Fact]
    public async Task Middleware_returns_499_when_the_client_aborts()
    {
        var context = new DefaultHttpContext
        {
            RequestAborted = new CancellationToken(canceled: true)
        };

        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new OperationCanceledException(),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status499ClientClosedRequest, context.Response.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();

        // Close pooled connections so SQLite releases the file and its side files.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            File.Delete(_dbPath + suffix);
    }

    /// <summary>
    /// A repository whose lookup takes 30 seconds unless its token is cancelled,
    /// so the test can cancel while the request is still running.
    /// </summary>
    private sealed class SlowCollectionRepository : ICollectionRepository
    {
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Cancelled { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool Saved { get; private set; }

        public async Task<Collection?> GetByIdAsync(int id, CancellationToken cancellationToken)
        {
            Started.TrySetResult();

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Cancelled.TrySetResult();
                throw;
            }

            return new Collection("Slow collection", "user-1");
        }

        public Task UpdateAsync(Collection collection, CancellationToken cancellationToken)
        {
            Saved = true;
            return Task.CompletedTask;
        }

        public Task AddAsync(Collection collection, CancellationToken cancellationToken)
        {
            Saved = true;
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }
}
