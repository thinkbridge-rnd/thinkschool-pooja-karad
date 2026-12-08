using OrderRefactor.Models;

namespace OrderRefactor.Services.Pricing;

/// <summary>Pricing stages, executed in declaration order.</summary>
public enum PricingStage
{
    LineDiscount,
    OrderDiscount,
    Shipping,
    Tax,
    Status
}

/// <summary>A single pricing or business rule applied while an order is being priced.</summary>
public interface IPricingRule
{
    PricingStage Stage { get; }
    void Apply(PricingContext context);
}

/// <summary>The order being priced, the request it came from and the messages to return.</summary>
public sealed class PricingContext(CreateOrderRequest request, Order order)
{
    public CreateOrderRequest Request { get; } = request;
    public Order Order { get; } = order;
    public List<string> Messages { get; } = [];
    public decimal Total => Order.Subtotal - Order.Discount + Order.Tax + Order.Shipping;
}
