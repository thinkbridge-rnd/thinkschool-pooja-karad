using QuotesApi.Services;

namespace QuotesApi.Domain;

/// <summary>
/// Aggregate root: a named, curated set of quotes owned by a user.
/// All changes go through its methods, so the invariants always hold.
/// </summary>
public class Collection
{
    public const int NameMinLength = 3;
    public const int NameMaxLength = 80;
    public const int MaxItems = 50;

    private readonly List<CollectionItem> _items = [];

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string OwnerId { get; private set; } = string.Empty;
    public IReadOnlyList<CollectionItem> Items => _items.AsReadOnly();

    // Used by EF Core when loading from the database.
    private Collection()
    {
    }

    public Collection(string? name, string? ownerId)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new DomainException("OwnerId is required.");

        Rename(name);
        OwnerId = ownerId.Trim();
    }

    public void Rename(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;

        if (trimmed.Length is < NameMinLength or > NameMaxLength)
            throw new DomainException(
                $"Name must be between {NameMinLength} and {NameMaxLength} characters.");

        Name = trimmed;
    }

    // The clock is passed in because EF Core, not DI, creates this entity.
    public void AddItem(int quoteId, IClock clock)
    {
        if (_items.Any(item => item.QuoteId == quoteId))
            throw new DomainException($"Quote {quoteId} is already in this collection.");

        if (_items.Count >= MaxItems)
            throw new DomainException($"A collection can hold at most {MaxItems} quotes.");

        _items.Add(new CollectionItem(quoteId, clock.UtcNow.UtcDateTime));
    }

    public void RemoveItem(int quoteId)
    {
        var item = _items.FirstOrDefault(item => item.QuoteId == quoteId)
            ?? throw new DomainException($"Quote {quoteId} is not in this collection.");

        _items.Remove(item);
    }
}
