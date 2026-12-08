using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderRefactor.Data;
using OrderRefactor.Models;
using Xunit;

namespace OrderRefactor.Tests;

public class OrderIntegrationTests
{
    [Fact]
    public async Task PostPersistsSingleItemAndReducesStock()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var factory = new OrderFactory(connection);
        using var client = factory.CreateClient();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
            db.Products.Add(new Product { Id = 1, Name = "Widget", Price = 12m, StockQuantity = 5, IsActive = true });
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            CustomerName = "Customer",
            Items = [new CreateOrderItemRequest { ProductId = 1, Quantity = 2 }]
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(result);
        Assert.Equal(24m, result.Subtotal);
        Assert.Single(result.Items);
        using var verification = factory.Services.CreateScope();
        var savedDb = verification.ServiceProvider.GetRequiredService<OrderDbContext>();
        Assert.Equal(3, (await savedDb.Products.SingleAsync()).StockQuantity);
        var order = await savedDb.Orders.Include(o => o.Items).SingleAsync();
        Assert.Equal(result.OrderId, order.Id);
        Assert.Single(order.Items);
    }

    [Fact]
    public async Task FailedStockReservationRollsBackEarlierUpdates()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OrderDbContext>().UseSqlite(connection).Options;
        await using var db = new OrderDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Products.AddRange(
            new Product { Id = 1, Price = 1, StockQuantity = 5, IsActive = true },
            new Product { Id = 2, Price = 1, StockQuantity = 0, IsActive = true });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var saved = await new OrderRepository(db).SaveAsync(
            new Order { CustomerName = "Customer" },
            new Dictionary<int, int> { [1] = 2, [2] = 1 }, CancellationToken.None);

        Assert.False(saved);
        Assert.Equal(5, (await db.Products.SingleAsync(product => product.Id == 1)).StockQuantity);
        Assert.Empty(await db.Orders.ToListAsync());
    }

    [Fact]
    public async Task FailedOrderInsertPropagatesErrorAndRollsBackStock()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<OrderDbContext>().UseSqlite(connection).Options;
        await using var db = new OrderDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Products.Add(new Product { Id = 1, Price = 1, StockQuantity = 5, IsActive = true });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DbUpdateException>(() => new OrderRepository(db).SaveAsync(
            new Order { CustomerName = null! },
            new Dictionary<int, int> { [1] = 2 }, CancellationToken.None));

        Assert.Equal(5, (await db.Products.AsNoTracking().SingleAsync()).StockQuantity);
        Assert.Empty(await db.Orders.AsNoTracking().ToListAsync());
    }

    private sealed class OrderFactory(SqliteConnection connection) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<OrderDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<OrderDbContext>>();
                services.AddDbContext<OrderDbContext>(options => options.UseSqlite(connection));
            });
        }
    }
}
