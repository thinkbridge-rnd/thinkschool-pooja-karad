namespace QuotesApi.Services;

/// <summary>
/// Production clock. Stateless and thread-safe, so it is registered as a singleton.
/// </summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
