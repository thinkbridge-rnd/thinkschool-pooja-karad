namespace QuotesApi.Services;

/// <summary>
/// Abstraction over the system clock, so code never calls DateTime.UtcNow directly
/// and tests can supply a fixed time.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
