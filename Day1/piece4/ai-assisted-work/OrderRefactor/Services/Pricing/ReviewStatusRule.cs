namespace OrderRefactor.Services.Pricing;

/// <summary>Orders above a total threshold require manual review.</summary>
public sealed class ReviewStatusRule : IPricingRule
{
    private const decimal ReviewThreshold = 1000m;

    public PricingStage Stage => PricingStage.Status;

    public void Apply(PricingContext context)
    {
        context.Order.Status = context.Total > ReviewThreshold ? "Review" : "Pending";
        if (context.Order.Status == "Review")
            context.Messages.Add("Order requires review");
    }
}
