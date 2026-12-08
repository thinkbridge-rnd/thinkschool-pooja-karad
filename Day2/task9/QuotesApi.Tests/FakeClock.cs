using QuotesApi.Services;

namespace QuotesApi.Tests;

/// <summary>
/// Test clock: returns whatever time the test sets, and only moves when told to.
/// </summary>
public sealed class FakeClock : IClock
{
    public FakeClock(DateTimeOffset now) => UtcNow = now;

    public DateTimeOffset UtcNow { get; set; }

    public void Advance(TimeSpan by) => UtcNow += by;
}
