using FluentAssertions;
using QuotesApi.Domain;
using QuotesApi.Services;

namespace QuotesApi.Tests.Domain;

/// <summary>
/// Every invariant the Collection aggregate enforces. Pure in-memory tests:
/// no DbContext, no fixtures, no setup methods.
/// </summary>
public class CollectionInvariantTests
{
    private const string Owner = "user-1";
    private static readonly IClock Clock = new StubClock();

    // ---- Required invariants ----

    [Fact]
    public void Empty_name_throws()
    {
        var act = () => new Collection("", Owner);

        act.Should().Throw<DomainException>().WithMessage("Name must be between*");
    }

    [Fact]
    public void Name_longer_than_80_chars_throws()
    {
        var act = () => new Collection(new string('a', Collection.NameMaxLength + 1), Owner);

        act.Should().Throw<DomainException>().WithMessage("Name must be between*");
    }

    [Fact]
    public void Adding_the_51st_item_throws()
    {
        var collection = WithItems(Collection.MaxItems);

        var act = () => collection.AddItem(Collection.MaxItems + 1, Clock);

        act.Should().Throw<DomainException>().WithMessage("*at most 50 quotes*");
    }

    [Fact]
    public void Adding_a_duplicate_quote_id_throws()
    {
        var collection = WithItems(1);

        var act = () => collection.AddItem(1, Clock);

        act.Should().Throw<DomainException>().WithMessage("Quote 1 is already in this collection.");
    }

    [Fact]
    public void Removing_an_item_that_is_not_there_throws()
    {
        var collection = WithItems(0);

        var act = () => collection.RemoveItem(99);

        act.Should().Throw<DomainException>().WithMessage("Quote 99 is not in this collection.");
    }

    [Fact]
    public void Adding_then_removing_leaves_zero_items()
    {
        var collection = WithItems(0);

        collection.AddItem(7, Clock);
        collection.RemoveItem(7);

        collection.Items.Should().BeEmpty();
    }

    // ---- Boundaries and extra rules ----

    [Fact]
    public void Name_of_exactly_80_chars_is_allowed()
    {
        var collection = new Collection(new string('a', Collection.NameMaxLength), Owner);

        collection.Name.Should().HaveLength(Collection.NameMaxLength);
    }

    [Fact]
    public void Exactly_50_items_is_allowed()
    {
        var collection = WithItems(Collection.MaxItems);

        collection.Items.Should().HaveCount(Collection.MaxItems);
    }

    [Fact]
    public void Name_shorter_than_3_chars_throws()
    {
        var act = () => new Collection("ab", Owner);

        act.Should().Throw<DomainException>().WithMessage("Name must be between*");
    }

    [Fact]
    public void Whitespace_only_name_throws()
    {
        var act = () => new Collection("     ", Owner);

        act.Should().Throw<DomainException>().WithMessage("Name must be between*");
    }

    [Fact]
    public void Missing_owner_throws()
    {
        var act = () => new Collection("Favourites", " ");

        act.Should().Throw<DomainException>().WithMessage("OwnerId is required.");
    }

    [Fact]
    public void Name_is_trimmed()
    {
        var collection = new Collection("  Favourites  ", Owner);

        collection.Name.Should().Be("Favourites");
    }

    // ---- Helpers (plain static methods, not setup) ----

    private static Collection WithItems(int count)
    {
        var collection = new Collection("Favourites", Owner);
        for (var quoteId = 1; quoteId <= count; quoteId++)
            collection.AddItem(quoteId, Clock);
        return collection;
    }

    private sealed class StubClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
