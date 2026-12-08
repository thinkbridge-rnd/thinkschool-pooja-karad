using OrderRefactor.Data;
using OrderRefactor.Models;

namespace OrderRefactor.Services;

public sealed class OrderService(IOrderRepository repository) : IOrderService
{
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

        var messages = new List<string>();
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
            var lineTotal = product.Price * line.Quantity;
            if (line.Quantity >= 10)
            {
                lineTotal *= 0.95m;
                messages.Add("Bulk discount applied to " + product.Name);
            }

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Quantity = line.Quantity,
                UnitPrice = product.Price,
                LineTotal = lineTotal
            });
            order.Subtotal += lineTotal;
        }

        if (!string.IsNullOrEmpty(request.CouponCode))
        {
            var rate = string.Equals(request.CouponCode, "SAVE10", StringComparison.OrdinalIgnoreCase) ? 0.10m
                : string.Equals(request.CouponCode, "SAVE20", StringComparison.OrdinalIgnoreCase) ? 0.20m : 0m;
            var minimum = rate == 0.10m ? 50m : 200m;
            if (rate == 0)
                messages.Add("Coupon was not recognized");
            else if (order.Subtotal < minimum)
                messages.Add("Coupon requires a minimum purchase");
            else
            {
                order.Discount = order.Subtotal * rate;
                messages.Add("Coupon applied");
            }
        }

        if (request.IsPriorityCustomer && order.Subtotal >= 100)
            order.Discount += 5;

        order.Shipping = request.ShippingMethod == "express"
            ? order.Subtotal > 500 ? 10 : 20
            : order.Subtotal > 100 ? 0 : 8;
        var taxRate = request.State == "CA" ? 0.075m : request.State == "NY" ? 0.08m : 0.05m;
        order.Tax = (order.Subtotal - order.Discount) * taxRate;
        order.Total = order.Subtotal - order.Discount + order.Tax + order.Shipping;
        order.Status = order.Total > 1000 ? "Review" : "Pending";
        if (order.Status == "Review")
            messages.Add("Order requires review");

        if (!string.IsNullOrWhiteSpace(request.Email))
            order.IsRepeatCustomer = await repository.CountOrdersAsync(request.Email, cancellationToken) >= 5;

        if (!await repository.SaveAsync(order, quantities, cancellationToken))
            return new(null, "Stock changed while creating the order", true);

        var response = new OrderResponse(
            true, order.Id, order.CustomerName, order.CustomerEmail, order.Status,
            order.Subtotal, order.Discount, order.Tax, order.Shipping, order.Total,
            order.Items.Select(item => new OrderItemResponse(
                item.ProductId, item.ProductName, item.Quantity, item.UnitPrice, item.LineTotal)).ToArray(),
            messages, order.CreatedAt);
        return new(response, null);
    }
}
