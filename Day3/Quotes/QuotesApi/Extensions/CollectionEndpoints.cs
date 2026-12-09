using System.Security.Claims;
using QuotesApi.Authorization;
using QuotesApi.Services;

namespace QuotesApi.Extensions;

// Endpoints are thin: they take the request's CancellationToken (bound to
// HttpContext.RequestAborted), pass it to the service, and map the result to HTTP.
// Invariant violations throw DomainException, which the middleware turns into a 400.
// Every mutation needs the quotes.write scope; changing an existing collection also
// needs the caller to own it. GET stays open.
public static class CollectionEndpoints
{
    public static IEndpointRouteBuilder MapCollectionEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/collections");

        // POST: Create a collection, owned by the caller
        group.MapPost("/", async (
            CreateCollectionRequest request,
            ClaimsPrincipal user,
            ICollectionService service,
            CancellationToken cancellationToken) =>
        {
            // The owner comes from the token, never the body, so nobody can create
            // a collection in someone else's name.
            var collection = await service.CreateAsync(
                request.Name, user.FindFirst("sub")?.Value, cancellationToken);

            return Results.Created(
                $"/api/collections/{collection.Id}", collection);
        })
        .RequireAuthorization(Policies.CanEditQuotes);

        // GET: Retrieve a collection by ID
        group.MapGet("/{id:int}", async (
            int id,
            ICollectionService service,
            CancellationToken cancellationToken) =>
        {
            var collection = await service.GetAsync(id, cancellationToken);

            return collection is null
                ? Results.NotFound()
                : Results.Ok(collection);
        });

        // POST: Add a quote to a collection
        group.MapPost("/{id:int}/items", async (
            int id,
            AddCollectionItemRequest request,
            ICollectionService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.AddItemAsync(
                id, request.QuoteId, cancellationToken);

            return result.Outcome switch
            {
                AddItemOutcome.CollectionNotFound => Results.NotFound(),
                AddItemOutcome.QuoteNotFound => Results.Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Quote not found",
                    detail: $"Quote {request.QuoteId} does not exist."),
                _ => Results.Ok(result.Collection)
            };
        })
        .RequireAuthorization(Policies.CanEditQuotes, Policies.CanManageOwnCollection);

        // DELETE: Remove a quote from a collection
        group.MapDelete("/{id:int}/items/{quoteId:int}", async (
            int id,
            int quoteId,
            ICollectionService service,
            CancellationToken cancellationToken) =>
        {
            var collection = await service.RemoveItemAsync(
                id, quoteId, cancellationToken);

            return collection is null
                ? Results.NotFound()
                : Results.Ok(collection);
        })
        .RequireAuthorization(Policies.CanEditQuotes, Policies.CanManageOwnCollection);

        // DELETE: Delete a collection
        group.MapDelete("/{id:int}", async (
            int id,
            ICollectionService service,
            CancellationToken cancellationToken) =>
        {
            return await service.DeleteAsync(id, cancellationToken)
                ? Results.NoContent()
                : Results.NotFound();
        })
        .RequireAuthorization(Policies.CanEditQuotes, Policies.CanManageOwnCollection);

        return app;
    }
}

// OwnerId is no longer read from the body; an old client that still sends it is ignored.
public record CreateCollectionRequest(string? Name);

public record AddCollectionItemRequest(int QuoteId);
