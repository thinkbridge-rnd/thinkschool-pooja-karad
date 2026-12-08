namespace OrderRefactor.Services.Pricing;

/// <summary>A fixed discount for priority customers above a minimum subtotal.</summary>
public sealed class PriorityCustomerDiscountRule : IPricingRule
{
    private const decimal MinimumSubtotal = 100m;
    private const decimal DiscountAmount = 5m;

    public PricingStage Stage => PricingStage.OrderDiscount;

    public void Apply(PricingContext context)
    {
        if (context.Request.IsPriorityCustomer && context.Order.Subtotal >= MinimumSubtotal)
            context.Order.Discount += DiscountAmount;
    }
}
