using OrderRefactor.Data;
using OrderRefactor.Models;
using OrderRefactor.Services.Pricing;

namespace OrderRefactor.Services;

public sealed class OrderService(IOrderRepository repository, IEnumerable<IPricingRule>? rules = null) : IOrderService
{
    // A stable sort: rules within a stage keep their registration order.
    private readonly IPricingRule[] _rules = (rules ?? PricingRules.Default).OrderBy(rule => rule.Stage).ToArray();

    public async Task<OrderResult> CreateAsync(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerName))
            return new(null, "Customer name is required");
        if (request.Items is null || request.Items.Count == 0)
            return new(null, "Add at least one item");
        if (request.Items.Any(item => item is null || item.ProductId <= 0 || item.Quantity <= 0))
            return new(null, "Each item needs a valid product and positive quantity");

        var lines = request.Items.Select(item => item!).ToList();
        var quantities = new Dictionary<int, int>();
        foreach (var line in lines)
        {
            quantities.TryGetValue(line.ProductId, out var quantity);
            if ((long)quantity + line.Quantity > int.MaxValue)
                return new(null, "Total quantity is too large");
            quantities[line.ProductId] = quantity + line.Quantity;
        }

        var products = (await repository.GetProductsAsync(quantities.Keys.ToArray(), cancellationToken))
            .ToDictionary(product => product.Id);
        foreach (var (productId, quantity) in quantities)
        {
            if (!products.TryGetValue(productId, out var product))
                return new(null, $"Product {productId} not found");
            if (!product.IsActive)
                return new(null, $"Product {productId} is inactive");
            if (product.StockQuantity < quantity)
                return new(null, $"Not enough stock for product {productId}", true);
        }

        var order = new Order
        {
            CustomerName = request.CustomerName,
            CustomerEmail = request.Email,
            ShippingAddress = request.ShippingAddress,
            ShippingMethod = request.ShippingMethod,
            CreatedAt = DateTime.UtcNow
        };
        foreach (var line in lines)
        {
            var product = products[line.ProductId];
            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Quantity = line.Quantity,
                UnitPrice = product.Price,
                LineTotal = product.Price * line.Quantity
            });
        }
        order.Subtotal = order.Items.Sum(item => item.LineTotal);

        var pricing = new PricingContext(request, order);
        foreach (var rule in _rules)
            rule.Apply(pricing);
        order.Total = pricing.Total;

        if (!string.IsNullOrWhiteSpace(request.Email))
            order.IsRepeatCustomer = await repository.CountOrdersAsync(request.Email, cancellationToken) >= 5;

        if (!await repository.SaveAsync(order, quantities, cancellationToken))
            return new(null, "Stock changed while creating the order", true);

        var response = new OrderResponse(
            true, order.Id, order.CustomerName, order.CustomerEmail, order.Status,
            order.Subtotal, order.Discount, order.Tax, order.Shipping, order.Total,
            order.Items.Select(item => new OrderItemResponse(
                item.ProductId, item.ProductName, item.Quantity, item.UnitPrice, item.LineTotal)).ToArray(),
            pricing.Messages, order.CreatedAt);
        return new(response, null);
    }
}
