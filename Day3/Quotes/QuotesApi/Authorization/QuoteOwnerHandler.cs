using Microsoft.AspNetCore.Authorization;
using QuotesApi.Repositories;

namespace QuotesApi.Authorization;

/// <summary>
/// Succeeds when the caller's "sub" matches the quote's CreatedBy. Resolved from DI per
/// request, so it can use the scoped repository (and its DbContext).
/// </summary>
public sealed class QuoteOwnerHandler(IQuoteRepository quotes)
    : AuthorizationHandler<QuoteOwnerRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, QuoteOwnerRequirement requirement)
    {
        // For minimal API endpoints, the resource is the current HttpContext.
        if (context.Resource is not HttpContext httpContext
            || !int.TryParse(httpContext.GetRouteValue("id")?.ToString(), out var quoteId))
            return;

        var quote = await quotes.GetByIdAsync(quoteId, httpContext.RequestAborted);

        // No such quote: allow, so the endpoint can answer 404 instead of a misleading 403.
        if (quote is null)
        {
            context.Succeed(requirement);
            return;
        }

        if (quote.IsOwnedBy(context.User.FindFirst("sub")?.Value))
            context.Succeed(requirement);

        // Otherwise do nothing: the requirement stays unmet, and the caller gets 403.
    }
}
