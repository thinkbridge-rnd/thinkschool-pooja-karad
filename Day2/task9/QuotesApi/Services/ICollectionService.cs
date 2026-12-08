using QuotesApi.Domain;

namespace QuotesApi.Services;

/// <summary>
/// Use cases for collections. Every method does I/O, so every method takes a
/// CancellationToken as its last parameter and passes it on.
/// </summary>
public interface ICollectionService
{
    Task<Collection> CreateAsync(
        string? name, string? ownerId, CancellationToken cancellationToken);

    Task<Collection?> GetAsync(int id, CancellationToken cancellationToken);

    Task<AddItemResult> AddItemAsync(
        int collectionId, int quoteId, CancellationToken cancellationToken);

    /// <summary>Returns null when the collection does not exist.</summary>
    Task<Collection?> RemoveItemAsync(
        int collectionId, int quoteId, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}

public enum AddItemOutcome
{
    Added,
    CollectionNotFound,
    QuoteNotFound
}

public sealed record AddItemResult(AddItemOutcome Outcome, Collection? Collection)
{
    public static AddItemResult Added(Collection collection) =>
        new(AddItemOutcome.Added, collection);

    public static readonly AddItemResult CollectionNotFound =
        new(AddItemOutcome.CollectionNotFound, null);

    public static readonly AddItemResult QuoteNotFound =
        new(AddItemOutcome.QuoteNotFound, null);
}
