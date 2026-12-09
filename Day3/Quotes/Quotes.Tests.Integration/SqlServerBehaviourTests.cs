using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Quotes.Tests.Integration;

/// <summary>
/// Checks that only make sense on the real engine: SQLite stores dates as text, so it
/// would pass these even if the SQL Server column type were wrong.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class SqlServerBehaviourTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task PostQuote_ClockWithSubMillisecondTicks_CreatedAtRoundTripsExactly()
    {
        // Arrange: 10:30:00.1234567 has 100-nanosecond detail. SQL Server's old `datetime`
        // type rounds to ~3 ms and would lose it; `datetime2` (what EF maps to) keeps it.
        await using var factory = new QuotesApiFactory(sqlServer);
        using var client = factory.CreateClient();
        var tokens = await Api.LoginAsDemoUserAsync(client);
        var preciseTime = new DateTimeOffset(2026, 12, 9, 10, 30, 0, TimeSpan.Zero).AddTicks(1_234_567);
        factory.Clock.UtcNow = preciseTime;
        var quoteId = await Api.CreateQuoteAsync(client, tokens.AccessToken);

        // Act: read it back, so the value comes from the database, not from memory.
        var response = await client.GetAsync($"/api/quotes/{quoteId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var quote = await response.Content.ReadFromJsonAsync<JsonElement>();
        quote.GetProperty("createdAt").GetDateTime().Should().Be(preciseTime.UtcDateTime);
    }
}
