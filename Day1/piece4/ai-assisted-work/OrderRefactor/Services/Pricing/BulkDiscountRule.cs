namespace OrderRefactor.Services.Pricing;

/// <summary>5% off any order line with at least 10 units.</summary>
public sealed class BulkDiscountRule : IPricingRule
{
    private const int MinimumQuantity = 10;
    private const decimal DiscountedRate = 0.95m;

    public PricingStage Stage => PricingStage.LineDiscount;

    public void Apply(PricingContext context)
    {
        var order = context.Order;
        foreach (var item in order.Items.Where(item => item.Quantity >= MinimumQuantity))
        {
            item.LineTotal *= DiscountedRate;
            context.Messages.Add("Bulk discount applied to " + item.ProductName);
        }

        order.Subtotal = order.Items.Sum(item => item.LineTotal);
    }
}
