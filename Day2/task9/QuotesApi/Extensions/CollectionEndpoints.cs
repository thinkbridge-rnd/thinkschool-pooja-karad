using QuotesApi.Services;

namespace QuotesApi.Extensions;

// Endpoints are thin: they take the request's CancellationToken (bound to
// HttpContext.RequestAborted), pass it to the service, and map the result to HTTP.
// Invariant violations throw DomainException, which the middleware turns into a 400.
public static class CollectionEndpoints
{
    public static IEndpointRouteBuilder MapCollectionEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/collections");

        // POST: Create a collection
        group.MapPost("/", async (
            CreateCollectionRequest request,
            ICollectionService service,
            CancellationToken cancellationToken) =>
        {
            var collection = await service.CreateAsync(
                request.Name, request.OwnerId, cancellationToken);

            return Results.Created(
                $"/api/collections/{collection.Id}", collection);
        });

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
        });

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
        });

        // DELETE: Delete a collection
        group.MapDelete("/{id:int}", async (
            int id,
            ICollectionService service,
            CancellationToken cancellationToken) =>
        {
            return await service.DeleteAsync(id, cancellationToken)
                ? Results.NoContent()
                : Results.NotFound();
        });

        return app;
    }
}

public record CreateCollectionRequest(string? Name, string? OwnerId);

public record AddCollectionItemRequest(int QuoteId);
