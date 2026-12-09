using Microsoft.AspNetCore.Authorization;
using QuotesApi.Repositories;

namespace QuotesApi.Authorization;

/// <summary>"The caller owns this collection." Checked by CollectionOwnerHandler.</summary>
public sealed class CollectionOwnerRequirement : IAuthorizationRequirement;

/// <summary>
/// Succeeds when the caller's "sub" matches the collection's OwnerId. Scoped, so it can
/// use the request's repository (and its DbContext).
/// </summary>
public sealed class CollectionOwnerHandler(ICollectionRepository collections)
    : AuthorizationHandler<CollectionOwnerRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, CollectionOwnerRequirement requirement)
    {
        // For minimal API endpoints, the resource is the current HttpContext.
        if (context.Resource is not HttpContext httpContext
            || !int.TryParse(httpContext.GetRouteValue("id")?.ToString(), out var collectionId))
            return;

        var collection = await collections.GetByIdAsync(collectionId, httpContext.RequestAborted);

        // No such collection: allow, so the endpoint can answer 404 instead of a misleading 403.
        if (collection is null)
        {
            context.Succeed(requirement);
            return;
        }

        var userId = context.User.FindFirst("sub")?.Value;
        if (userId is not null && collection.OwnerId == userId)
            context.Succeed(requirement);

        // Otherwise do nothing: the requirement stays unmet, and the caller gets 403.
    }
}
