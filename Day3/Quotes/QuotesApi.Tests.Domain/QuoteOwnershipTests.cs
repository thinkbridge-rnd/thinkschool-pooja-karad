using QuotesApi.Models;
using QuotesApi.Services;
using Xunit;

namespace QuotesApi.Tests.Domain;

public class QuoteOwnershipTests
{
    private static readonly IClock Clock = new StubClock();

    [Fact]
    public void Creator_owns_the_quote()
    {
        var quote = Quote.Create("Ada", "Hello", Clock, createdBy: "user-1").Value!;

        Assert.True(quote.IsOwnedBy("user-1"));
        Assert.False(quote.IsOwnedBy("user-2"));
    }

    [Fact]
    public void Quote_without_a_recorded_creator_is_owned_by_nobody()
    {
        var quote = Quote.Create("Ada", "Hello", Clock).Value!;

        Assert.False(quote.IsOwnedBy("user-1"));
        Assert.False(quote.IsOwnedBy(null));
    }

    [Fact]
    public void Missing_user_id_owns_nothing()
    {
        var quote = Quote.Create("Ada", "Hello", Clock, createdBy: "user-1").Value!;

        Assert.False(quote.IsOwnedBy(null));
    }

    private sealed class StubClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
