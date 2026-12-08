using OrderRefactor.Data;
using OrderRefactor.Models;
using OrderRefactor.Services;
using Xunit;

namespace OrderRefactor.Tests;

// Characterization tests: they exercise pricing through OrderService so they pin the
// observable behavior independently of how the rules are implemented internally.
public class PricingRulesTests
{
    [Theory]
    [InlineData(9, 90, false)]
    [InlineData(10, 95, true)]
    public async Task BulkDiscountStartsAtTenUnitsPerLine(int quantity, decimal subtotal, bool applied)
    {
        var response = await Run(new CreateOrderRequest(), (Product(1, 10m, "Widget"), quantity));

        Assert.Equal(subtotal, response.Subtotal);
        Assert.Equal(applied, response.Messages.Contains("Bulk discount applied to Widget"));
        Assert.Equal(subtotal, response.Items.Single().LineTotal);
    }

    [Fact]
    public async Task BulkDiscountUsesLineQuantityNotCombinedProductQuantity()
    {
        var response = await Run(new CreateOrderRequest(), (Product(1, 10m), 5), (Product(1, 10m), 5));

        Assert.Equal(100m, response.Subtotal);
        Assert.Empty(response.Messages);
    }

    [Theory]
    [InlineData("SAVE10", 49.99, 0, "Coupon requires a minimum purchase")]
    [InlineData("SAVE10", 50, 5, "Coupon applied")]
    [InlineData("save20", 199.99, 0, "Coupon requires a minimum purchase")]
    [InlineData("Save20", 200, 40, "Coupon applied")]
    [InlineData("BOGUS", 500, 0, "Coupon was not recognized")]
    public async Task CouponRatesMinimumsAndMessages(string code, decimal price, decimal discount, string message)
    {
        var response = await Run(new CreateOrderRequest { CouponCode = code }, (Product(1, price), 1));

        Assert.Equal(discount, response.Discount);
        Assert.Equal([message], response.Messages);
    }

    [Theory]
    [InlineData(true, 99.99, 0)]
    [InlineData(true, 100, 5)]
    [InlineData(false, 100, 0)]
    public async Task PriorityDiscountRequiresSubtotalOfAtLeast100(bool priority, decimal price, decimal discount)
    {
        var response = await Run(new CreateOrderRequest { IsPriorityCustomer = priority }, (Product(1, price), 1));

        Assert.Equal(discount, response.Discount);
    }

    [Fact]
    public async Task PriorityDiscountStacksWithCoupon()
    {
        var response = await Run(
            new CreateOrderRequest { IsPriorityCustomer = true, CouponCode = "SAVE10" }, (Product(1, 100m), 1));

        Assert.Equal(15m, response.Discount);
    }

    [Theory]
    [InlineData("express", 500, 20)]
    [InlineData("express", 500.01, 10)]
    [InlineData("Express", 50, 8)]
    [InlineData(null, 100, 8)]
    [InlineData("standard", 100.01, 0)]
    public async Task ShippingByMethodAndSubtotal(string? method, decimal price, decimal shipping)
    {
        var response = await Run(new CreateOrderRequest { ShippingMethod = method }, (Product(1, price), 1));

        Assert.Equal(shipping, response.Shipping);
    }

    [Theory]
    [InlineData("CA", 7.5)]
    [InlineData("NY", 8)]
    [InlineData("TX", 5)]
    [InlineData("ca", 5)]
    [InlineData(null, 5)]
    public async Task TaxRateByState(string? state, decimal expectedTax)
    {
        var response = await Run(new CreateOrderRequest { State = state }, (Product(1, 100m), 1));

        Assert.Equal(expectedTax, response.Tax);
    }

    [Fact]
    public async Task TaxIsCalculatedAfterDiscounts()
    {
        var response = await Run(
            new CreateOrderRequest { State = "NY", CouponCode = "SAVE20", IsPriorityCustomer = true },
            (Product(1, 200m), 1));

        Assert.Equal(45m, response.Discount);
        Assert.Equal(12.4m, response.Tax);
        Assert.Equal(167.4m, response.Total);
    }

    [Theory]
    [InlineData(952.38, 999.999, "Pending")]
    [InlineData(952.39, 1000.0095, "Review")]
    public async Task OrdersOver1000RequireReview(decimal price, decimal total, string status)
    {
        var response = await Run(new CreateOrderRequest(), (Product(1, price), 1));

        Assert.Equal(total, response.Total);
        Assert.Equal(status, response.Status);
        Assert.Equal(status == "Review", response.Messages.Contains("Order requires review"));
    }

    [Fact]
    public async Task MessagesFollowPricingOrder()
    {
        var response = await Run(
            new CreateOrderRequest { CouponCode = "SAVE10" },
            (Product(1, 50m, "A"), 10), (Product(2, 100m, "B"), 10));

        Assert.Equal(1425m, response.Subtotal);
        Assert.Equal(142.5m, response.Discount);
        Assert.Equal(64.125m, response.Tax);
        Assert.Equal(0m, response.Shipping);
        Assert.Equal(1346.625m, response.Total);
        Assert.Equal(
            ["Bulk discount applied to A", "Bulk discount applied to B", "Coupon applied", "Order requires review"],
            response.Messages);
    }

    private static Product Product(int id, decimal price, string? name = null) =>
        new() { Id = id, Name = name, Price = price, StockQuantity = 1000, IsActive = true };

    private static async Task<OrderResponse> Run(CreateOrderRequest request, params (Product Product, int Quantity)[] lines)
    {
        var products = lines.Select(line => line.Product).DistinctBy(product => product.Id).ToArray();
        var result = await new OrderService(new FakeRepository(products)).CreateAsync(request with
        {
            CustomerName = "Customer",
            Items = lines.Select(line => (CreateOrderItemRequest?)new CreateOrderItemRequest
            {
                ProductId = line.Product.Id,
                Quantity = line.Quantity
            }).ToList()
        }, CancellationToken.None);

        Assert.Null(result.Error);
        return result.Response!;
    }

    private sealed class FakeRepository(Product[] products) : IOrderRepository
    {
        public Task<IReadOnlyList<Product>> GetProductsAsync(int[] ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Product>>(products.Where(product => ids.Contains(product.Id)).ToArray());

        public Task<int> CountOrdersAsync(string email, CancellationToken cancellationToken) => Task.FromResult(0);

        public Task<bool> SaveAsync(Order order, IReadOnlyDictionary<int, int> quantities, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }
}
