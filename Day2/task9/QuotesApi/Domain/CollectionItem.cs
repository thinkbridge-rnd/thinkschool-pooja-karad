namespace QuotesApi.Domain;

/// <summary>
/// Value object: a quote inside a collection. Immutable, and compared by value.
/// </summary>
public sealed record CollectionItem(int QuoteId, DateTime AddedAt);
