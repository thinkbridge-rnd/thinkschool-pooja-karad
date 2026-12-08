namespace OrderRefactor.Services.Pricing;

/// <summary>Percentage coupons that require a minimum subtotal.</summary>
public sealed class CouponDiscountRule : IPricingRule
{
    private static readonly Dictionary<string, (decimal Rate, decimal MinimumSubtotal)> Coupons =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["SAVE10"] = (0.10m, 50m),
            ["SAVE20"] = (0.20m, 200m)
        };

    public PricingStage Stage => PricingStage.OrderDiscount;

    public void Apply(PricingContext context)
    {
        var code = context.Request.CouponCode;
        if (string.IsNullOrEmpty(code))
            return;

        if (!Coupons.TryGetValue(code, out var coupon))
            context.Messages.Add("Coupon was not recognized");
        else if (context.Order.Subtotal < coupon.MinimumSubtotal)
            context.Messages.Add("Coupon requires a minimum purchase");
        else
        {
            context.Order.Discount += context.Order.Subtotal * coupon.Rate;
            context.Messages.Add("Coupon applied");
        }
    }
}
