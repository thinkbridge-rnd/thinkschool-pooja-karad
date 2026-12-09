using QuotesApi.Services;

namespace Quotes.Tests.Unit;

/// <summary>
/// Test clock: returns the time the test sets, and only moves when the test says so.
/// Tests create it explicitly in their Arrange step.
/// </summary>
public sealed class FakeClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = now;

    public void Advance(TimeSpan by) => UtcNow += by;
}
