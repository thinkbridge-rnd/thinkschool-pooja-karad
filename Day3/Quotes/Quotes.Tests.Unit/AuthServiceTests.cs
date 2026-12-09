using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Options;
using QuotesApi.Services;

namespace Quotes.Tests.Unit;

// AuthService uses QuotesDbContext directly (no repository interface), so these tests
// give it an in-memory SQLite database instead of a mock, and a FakeClock for time.
public class AuthServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RefreshAsync_ActiveToken_ReturnsNewPairAndRevokesOldToken()
    {
        // Arrange
        await using var db = await InMemoryQuotesDb.CreateAsync();
        var clock = new FakeClock(Start);
        var familyId = await SeedRefreshTokenAsync(db.Context, "refresh-1", expiresAt: Start.AddDays(7));
        var sut = NewAuthService(db.Context, clock);

        // Act
        var tokens = await sut.RefreshAsync("refresh-1", CancellationToken.None);

        // Assert
        tokens.Should().NotBeNull();
        tokens!.RefreshToken.Should().NotBe("refresh-1");
        var family = await TokensInFamilyAsync(db.Context, familyId);
        family.Should().HaveCount(2);
        family.Single(t => t.TokenHash == Sha256("refresh-1")).WasReplaced.Should().BeTrue();
    }

    [Fact]
    public async Task RefreshAsync_AlreadyRotatedTokenReused_RevokesWholeFamilyAndReturnsNull()
    {
        // Arrange
        await using var db = await InMemoryQuotesDb.CreateAsync();
        var clock = new FakeClock(Start);
        var familyId = await SeedRefreshTokenAsync(db.Context, "refresh-1", expiresAt: Start.AddDays(7));
        var sut = NewAuthService(db.Context, clock);
        var rotated = await sut.RefreshAsync("refresh-1", CancellationToken.None);

        // Act: the old, already-rotated token is presented again.
        var reuse = await sut.RefreshAsync("refresh-1", CancellationToken.None);

        // Assert
        reuse.Should().BeNull();
        var family = await TokensInFamilyAsync(db.Context, familyId);
        family.Should().HaveCount(2).And.OnlyContain(t => t.RevokedAt != null);
        (await sut.RefreshAsync(rotated!.RefreshToken, CancellationToken.None))
            .Should().BeNull("the newest token dies with its family");
    }

    [Fact]
    public async Task RefreshAsync_TokenPastExpiry_ReturnsNull()
    {
        // Arrange
        await using var db = await InMemoryQuotesDb.CreateAsync();
        var clock = new FakeClock(Start);
        await SeedRefreshTokenAsync(db.Context, "refresh-1", expiresAt: Start.AddDays(7));
        var sut = NewAuthService(db.Context, clock);
        clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));

        // Act
        var tokens = await sut.RefreshAsync("refresh-1", CancellationToken.None);

        // Assert
        tokens.Should().BeNull();
    }

    [Fact]
    public async Task RefreshAsync_UnknownToken_ReturnsNull()
    {
        // Arrange
        await using var db = await InMemoryQuotesDb.CreateAsync();
        var clock = new FakeClock(Start);
        var sut = NewAuthService(db.Context, clock);

        // Act
        var tokens = await sut.RefreshAsync("never-issued", CancellationToken.None);

        // Assert
        tokens.Should().BeNull();
    }

    // ---- Explicit helpers, called from each test's Arrange step ----

    private static AuthService NewAuthService(QuotesDbContext db, FakeClock clock) =>
        new(
            db,
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                Issuer = "QuotesApi",
                Audience = "QuotesApi",
                SigningKey = "unit-test-signing-key-0123456789-abcdefghij",
                AccessTokenMinutes = 15,
                RefreshTokenDays = 7
            }),
            clock,
            NullLogger<AuthService>.Instance);

    // Stores a user and one refresh token for the raw value given; returns its family.
    private static async Task<Guid> SeedRefreshTokenAsync(
        QuotesDbContext db, string rawToken, DateTimeOffset expiresAt)
    {
        var user = User.Create("demo@quotes.local", "not-a-real-hash");
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var familyId = Guid.NewGuid();
        db.RefreshTokens.Add(RefreshToken.Issue(
            user.Id, familyId, Sha256(rawToken), Start.UtcDateTime, expiresAt.UtcDateTime));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return familyId;
    }

    // Reads straight from the database (bulk revocation bypasses the change tracker).
    private static Task<List<RefreshToken>> TokensInFamilyAsync(QuotesDbContext db, Guid familyId) =>
        db.RefreshTokens.AsNoTracking().Where(t => t.FamilyId == familyId).ToListAsync();

    // Same hashing as AuthService: the database stores only SHA-256 hex of the token.
    private static string Sha256(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
