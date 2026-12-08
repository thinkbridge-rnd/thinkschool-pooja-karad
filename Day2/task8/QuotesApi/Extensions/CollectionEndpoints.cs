using QuotesApi.Domain;
using QuotesApi.Repositories;
using QuotesApi.Services;

namespace QuotesApi.Extensions;

// Endpoints only load the aggregate, call its methods and save it.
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
            ICollectionRepository repository,
            CancellationToken cancellationToken) =>
        {
            var collection = new Collection(request.Name, request.OwnerId);

            await repository.AddAsync(collection, cancellationToken);

            return Results.Created(
                $"/api/collections/{collection.Id}", collection);
        });

        // GET: Retrieve a collection by ID
        group.MapGet("/{id:int}", async (
            int id,
            ICollectionRepository repository,
            CancellationToken cancellationToken) =>
        {
            var collection = await repository.GetByIdAsync(id, cancellationToken);

            return collection is null
                ? Results.NotFound()
                : Results.Ok(collection);
        });

        // POST: Add a quote to a collection
        group.MapPost("/{id:int}/items", async (
            int id,
            AddCollectionItemRequest request,
            ICollectionRepository collections,
            IQuoteRepository quotes,
            IClock clock,
            CancellationToken cancellationToken) =>
        {
            var collection = await collections.GetByIdAsync(id, cancellationToken);
            if (collection is null)
                return Results.NotFound();

            if (await quotes.GetByIdAsync(request.QuoteId, cancellationToken) is null)
                return Results.Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Quote not found",
                    detail: $"Quote {request.QuoteId} does not exist.");

            collection.AddItem(request.QuoteId, clock);

            await collections.UpdateAsync(collection, cancellationToken);

            return Results.Ok(collection);
        });

        // DELETE: Remove a quote from a collection
        group.MapDelete("/{id:int}/items/{quoteId:int}", async (
            int id,
            int quoteId,
            ICollectionRepository repository,
            CancellationToken cancellationToken) =>
        {
            var collection = await repository.GetByIdAsync(id, cancellationToken);
            if (collection is null)
                return Results.NotFound();

            collection.RemoveItem(quoteId);

            await repository.UpdateAsync(collection, cancellationToken);

            return Results.Ok(collection);
        });

        // DELETE: Delete a collection
        group.MapDelete("/{id:int}", async (
            int id,
            ICollectionRepository repository,
            CancellationToken cancellationToken) =>
        {
            return await repository.DeleteAsync(id, cancellationToken)
                ? Results.NoContent()
                : Results.NotFound();
        });

        return app;
    }
}

public record CreateCollectionRequest(string? Name, string? OwnerId);

public record AddCollectionItemRequest(int QuoteId);
