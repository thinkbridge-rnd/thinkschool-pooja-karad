using QuotesApi.Domain;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Services;

namespace Quotes.Tests.Unit;

// CollectionService depends only on interfaces, so NSubstitute replaces the
// repositories and FakeClock replaces time.
public class CollectionServiceTests
{
    [Fact]
    public async Task AddItemAsync_CollectionAndQuoteExist_StampsAddedAtFromClockAndSaves()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);
        var collection = new Collection("Favourites", "user-1");
        var collections = Substitute.For<ICollectionRepository>();
        collections.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns(collection);
        var quotes = Substitute.For<IQuoteRepository>();
        quotes.GetByIdAsync(3, Arg.Any<CancellationToken>())
            .Returns(Quote.Create("Seneca", "Luck is preparation.", clock).Value);
        var sut = new CollectionService(collections, quotes, clock);

        // Act
        var result = await sut.AddItemAsync(7, 3, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(AddItemOutcome.Added);
        collection.Items.Should().ContainSingle()
            .Which.Should().Be(new CollectionItem(3, now.UtcDateTime));
        await collections.Received(1).UpdateAsync(collection, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddItemAsync_CollectionMissing_ReturnsCollectionNotFoundAndDoesNotSave()
    {
        // Arrange
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var collections = Substitute.For<ICollectionRepository>();
        collections.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns((Collection?)null);
        var quotes = Substitute.For<IQuoteRepository>();
        var sut = new CollectionService(collections, quotes, clock);

        // Act
        var result = await sut.AddItemAsync(7, 3, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(AddItemOutcome.CollectionNotFound);
        await quotes.DidNotReceive().GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
        await collections.DidNotReceive().UpdateAsync(Arg.Any<Collection>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddItemAsync_QuoteMissing_ReturnsQuoteNotFoundAndDoesNotSave()
    {
        // Arrange
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var collection = new Collection("Favourites", "user-1");
        var collections = Substitute.For<ICollectionRepository>();
        collections.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns(collection);
        var quotes = Substitute.For<IQuoteRepository>();
        quotes.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns((Quote?)null);
        var sut = new CollectionService(collections, quotes, clock);

        // Act
        var result = await sut.AddItemAsync(7, 3, CancellationToken.None);

        // Assert
        result.Outcome.Should().Be(AddItemOutcome.QuoteNotFound);
        collection.Items.Should().BeEmpty();
        await collections.DidNotReceive().UpdateAsync(Arg.Any<Collection>(), Arg.Any<CancellationToken>());
    }
}
