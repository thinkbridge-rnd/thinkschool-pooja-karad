namespace OrderRefactor.Services.Pricing;

/// <summary>State sales tax on the discounted subtotal.</summary>
public sealed class TaxRule : IPricingRule
{
    private const decimal DefaultRate = 0.05m;

    // State codes are matched exactly (case-sensitive), as before.
    private static readonly Dictionary<string, decimal> StateRates = new(StringComparer.Ordinal)
    {
        ["CA"] = 0.075m,
        ["NY"] = 0.08m
    };

    public PricingStage Stage => PricingStage.Tax;

    public void Apply(PricingContext context)
    {
        var state = context.Request.State;
        var rate = state is not null && StateRates.TryGetValue(state, out var stateRate) ? stateRate : DefaultRate;
        context.Order.Tax = (context.Order.Subtotal - context.Order.Discount) * rate;
    }
}
