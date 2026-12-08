using OrderRefactor.Data;
using OrderRefactor.Models;
using OrderRefactor.Services;
using Xunit;

namespace OrderRefactor.Tests;

public class OrderServiceTests
{
    [Fact]
    public async Task MissingProductReturnsErrorInsteadOfDereferencingNull()
    {
        var repository = new FakeRepository();
        var result = await new OrderService(repository).CreateAsync(Request((42, 1)), CancellationToken.None);

        Assert.Equal("Product 42 not found", result.Error);
        Assert.False(repository.Saved);
    }

    [Fact]
    public async Task ProcessesEveryLineIncludingLast()
    {
        var repository = new FakeRepository(
            new Product { Id = 1, Name = "First", Price = 10, StockQuantity = 5, IsActive = true },
            new Product { Id = 2, Name = "Last", Price = 20, StockQuantity = 5, IsActive = true });
        var result = await new OrderService(repository).CreateAsync(Request((1, 1), (2, 2)), CancellationToken.None);

        Assert.NotNull(result.Response);
        Assert.Equal(2, result.Response.Items.Count);
        Assert.Equal(50m, result.Response.Subtotal);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task DuplicateLinesCannotExceedCombinedStock()
    {
        var repository = new FakeRepository(
            new Product { Id = 1, Price = 10, StockQuantity = 3, IsActive = true });
        var result = await new OrderService(repository).CreateAsync(Request((1, 2), (1, 2)), CancellationToken.None);

        Assert.True(result.IsConflict);
        Assert.False(repository.Saved);
    }

    [Fact]
    public async Task AppliesBulkCouponTaxAndShippingRules()
    {
        var repository = new FakeRepository(
            new Product { Id = 1, Price = 10, StockQuantity = 20, IsActive = true });
        var request = new CreateOrderRequest
        {
            CustomerName = "Customer",
            CouponCode = "save10",
            State = "CA",
            IsPriorityCustomer = true,
            Items = [new CreateOrderItemRequest { ProductId = 1, Quantity = 10 }]
        };
        var result = await new OrderService(repository).CreateAsync(request, CancellationToken.None);

        Assert.NotNull(result.Response);
        Assert.Equal(95m, result.Response.Subtotal);
        Assert.Equal(9.5m, result.Response.Discount);
        Assert.Equal(6.4125m, result.Response.Tax);
        Assert.Equal(8m, result.Response.Shipping);
        Assert.Equal(99.9125m, result.Response.Total);
    }

    private static CreateOrderRequest Request(params (int ProductId, int Quantity)[] lines) => new()
    {
        CustomerName = "Customer",
        Items = lines.Select(line => (CreateOrderItemRequest?)new CreateOrderItemRequest
        {
            ProductId = line.ProductId,
            Quantity = line.Quantity
        }).ToList()
    };

    private sealed class FakeRepository(params Product[] products) : IOrderRepository
    {
        public bool Saved { get; private set; }

        public Task<IReadOnlyList<Product>> GetProductsAsync(int[] ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Product>>(products.Where(product => ids.Contains(product.Id)).ToArray());

        public Task<int> CountOrdersAsync(string email, CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<bool> SaveAsync(Order order, IReadOnlyDictionary<int, int> quantities, CancellationToken cancellationToken)
        {
            Saved = true;
            order.Id = 1;
            return Task.FromResult(true);
        }
    }
}
