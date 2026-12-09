using QuotesApi.Domain;
using QuotesApi.Repositories;

namespace QuotesApi.Services;

/// <summary>
/// The cancellation token from the request flows endpoint → service → repository → EF Core.
/// Every await passes it on; awaiting without it would be a bug.
/// </summary>
public sealed class CollectionService : ICollectionService
{
    private readonly ICollectionRepository _collections;
    private readonly IQuoteRepository _quotes;
    private readonly IClock _clock;

    public CollectionService(
        ICollectionRepository collections,
        IQuoteRepository quotes,
        IClock clock)
    {
        _collections = collections;
        _quotes = quotes;
        _clock = clock;
    }

    public async Task<Collection> CreateAsync(
        string? name, string? ownerId, CancellationToken cancellationToken)
    {
        var collection = new Collection(name, ownerId);

        await _collections.AddAsync(collection, cancellationToken);

        return collection;
    }

    // No async work of its own, so no async/await: return the repository's Task directly.
    public Task<Collection?> GetAsync(int id, CancellationToken cancellationToken) =>
        _collections.GetByIdAsync(id, cancellationToken);

    public async Task<AddItemResult> AddItemAsync(
        int collectionId, int quoteId, CancellationToken cancellationToken)
    {
        var collection = await _collections.GetByIdAsync(collectionId, cancellationToken);
        if (collection is null)
            return AddItemResult.CollectionNotFound;

        if (await _quotes.GetByIdAsync(quoteId, cancellationToken) is null)
            return AddItemResult.QuoteNotFound;

        collection.AddItem(quoteId, _clock);

        // Last check before writing: never commit a change for a client that has gone.
        cancellationToken.ThrowIfCancellationRequested();

        await _collections.UpdateAsync(collection, cancellationToken);

        return AddItemResult.Added(collection);
    }

    public async Task<Collection?> RemoveItemAsync(
        int collectionId, int quoteId, CancellationToken cancellationToken)
    {
        var collection = await _collections.GetByIdAsync(collectionId, cancellationToken);
        if (collection is null)
            return null;

        collection.RemoveItem(quoteId);

        cancellationToken.ThrowIfCancellationRequested();

        await _collections.UpdateAsync(collection, cancellationToken);

        return collection;
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        _collections.DeleteAsync(id, cancellationToken);
}
