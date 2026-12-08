using QuotesApi.Domain;

namespace QuotesApi.Tests;

public class CollectionTests
{
    private static readonly DateTimeOffset FixedTime =
        new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AddItem_stamps_AddedAt_with_the_clock_time()
    {
        var clock = new FakeClock(FixedTime);
        var collection = new Collection("Favourites", "user-1");

        collection.AddItem(42, clock);

        var item = Assert.Single(collection.Items);
        Assert.Equal(FixedTime.UtcDateTime, item.AddedAt);
    }

    [Fact]
    public void AddItem_records_the_time_each_item_was_added()
    {
        var clock = new FakeClock(FixedTime);
        var collection = new Collection("Favourites", "user-1");

        collection.AddItem(1, clock);
        clock.Advance(TimeSpan.FromMinutes(5));
        collection.AddItem(2, clock);

        Assert.Equal(FixedTime.UtcDateTime, collection.Items[0].AddedAt);
        Assert.Equal(FixedTime.AddMinutes(5).UtcDateTime, collection.Items[1].AddedAt);
    }
}
