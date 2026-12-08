namespace QuotesApi.Tests;

/// <summary>
/// Values used only by the in-memory test host. Never used by the real app.
/// </summary>
public static class TestSettings
{
    // At least 32 bytes, as JwtOptions requires for HS256.
    public const string JwtSigningKey = "test-only-signing-key-0123456789-abcdefghij";

    public const string DemoEmail = "demo@quotes.local";
    public const string DemoPassword = "Test-Passw0rd!";
}
