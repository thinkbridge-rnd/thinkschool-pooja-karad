namespace OrderRefactor.Services.Pricing;

/// <summary>Express or standard shipping cost, reduced above a subtotal threshold.</summary>
public sealed class ShippingRule : IPricingRule
{
    private const string ExpressMethod = "express";
    private const decimal ExpressReducedThreshold = 500m;
    private const decimal ExpressReducedCost = 10m;
    private const decimal ExpressCost = 20m;
    private const decimal StandardFreeThreshold = 100m;
    private const decimal StandardCost = 8m;

    public PricingStage Stage => PricingStage.Shipping;

    public void Apply(PricingContext context)
    {
        var subtotal = context.Order.Subtotal;
        context.Order.Shipping = context.Request.ShippingMethod == ExpressMethod
            ? subtotal > ExpressReducedThreshold ? ExpressReducedCost : ExpressCost
            : subtotal > StandardFreeThreshold ? 0m : StandardCost;
    }
}
