namespace OrderRefactor.Services.Pricing;

public static class PricingRules
{
    /// <summary>The standard rule set. Add new rules here; OrderService needs no change.</summary>
    public static IReadOnlyList<IPricingRule> Default { get; } =
    [
        new BulkDiscountRule(),
        new CouponDiscountRule(),
        new PriorityCustomerDiscountRule(),
        new ShippingRule(),
        new TaxRule(),
        new ReviewStatusRule()
    ];

    /// <summary>Registers the standard rules. They are stateless, so singletons are safe.</summary>
    public static IServiceCollection AddPricingRules(this IServiceCollection services)
    {
        foreach (var rule in Default)
            services.AddSingleton(rule);
        return services;
    }
}
