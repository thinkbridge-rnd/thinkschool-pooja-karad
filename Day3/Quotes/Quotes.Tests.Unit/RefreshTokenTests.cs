using QuotesApi.Models;

namespace Quotes.Tests.Unit;

// RefreshToken holds the state that reuse detection reads: a token that was replaced
// has been rotated, so presenting it again means it leaked.
public class RefreshTokenTests
{
    [Fact]
    public void Revoke_WithReplacement_MarksTokenReplacedAndInactive()
    {
        // Arrange
        var now = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var token = RefreshToken.Issue(1, Guid.NewGuid(), "hash-1", now, now.AddDays(7));

        // Act
        token.Revoke(now.AddMinutes(5), replacedByTokenHash: "hash-2");

        // Assert
        token.WasReplaced.Should().BeTrue();
        token.ReplacedByTokenHash.Should().Be("hash-2");
        token.IsActive(now.AddMinutes(6)).Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]    // exactly at expiry
    [InlineData(60)]   // a minute after
    public void IsActive_AtOrAfterExpiry_ReturnsFalse(int secondsAfterExpiry)
    {
        // Arrange
        var now = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var expiresAt = now.AddDays(7);
        var token = RefreshToken.Issue(1, Guid.NewGuid(), "hash-1", now, expiresAt);

        // Act
        var isActive = token.IsActive(expiresAt.AddSeconds(secondsAfterExpiry));

        // Assert
        isActive.Should().BeFalse();
    }

    [Fact]
    public void Revoke_AlreadyRevoked_KeepsFirstRevocation()
    {
        // Arrange
        var now = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var token = RefreshToken.Issue(1, Guid.NewGuid(), "hash-1", now, now.AddDays(7));
        token.Revoke(now.AddMinutes(1), replacedByTokenHash: "hash-2");

        // Act
        token.Revoke(now.AddMinutes(9), replacedByTokenHash: "hash-3");

        // Assert
        token.RevokedAt.Should().Be(now.AddMinutes(1));
        token.ReplacedByTokenHash.Should().Be("hash-2");
    }
}
