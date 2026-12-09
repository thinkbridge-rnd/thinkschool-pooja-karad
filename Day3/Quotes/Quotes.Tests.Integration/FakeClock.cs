using QuotesApi.Services;

namespace Quotes.Tests.Integration;

/// <summary>Replaces SystemClock in the test host. Moves only when a test says so.</summary>
public sealed class FakeClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;

    public void Advance(TimeSpan by) => UtcNow += by;
}
