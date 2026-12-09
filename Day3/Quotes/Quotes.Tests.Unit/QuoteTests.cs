using QuotesApi.Models;

namespace Quotes.Tests.Unit;

public class QuoteTests
{
    [Fact]
    public void Create_ValidInput_ReturnsTrimmedQuoteStampedByClock()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 12, 9, 10, 30, 0, TimeSpan.Zero);
        var clock = new FakeClock(now);

        // Act
        var result = Quote.Create("  Seneca  ", "  Luck is preparation.  ", clock, createdBy: "user-1");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Author.Should().Be("Seneca");
        result.Value.Text.Should().Be("Luck is preparation.");
        result.Value.CreatedAt.Should().Be(now.UtcDateTime);
        result.Value.CreatedBy.Should().Be("user-1");
        result.Value.IsDeleted.Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_AuthorMissing_ReturnsFailure(string? author)
    {
        // Arrange
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);

        // Act
        var result = Quote.Create(author, "Luck is preparation.", clock);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be($"Author must be between 1 and {Quote.AuthorMaxLength} characters.");
    }

    [Fact]
    public void Create_AuthorLongerThanMax_ReturnsFailure()
    {
        // Arrange
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var author = new string('a', Quote.AuthorMaxLength + 1);

        // Act
        var result = Quote.Create(author, "Luck is preparation.", clock);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().StartWith("Author");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Create_TextMissing_ReturnsFailure(string? text)
    {
        // Arrange
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);

        // Act
        var result = Quote.Create("Seneca", text, clock);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be($"Text must be between 1 and {Quote.TextMaxLength} characters.");
    }

    [Fact]
    public void Create_TextLongerThanMax_ReturnsFailure()
    {
        // Arrange
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var text = new string('t', Quote.TextMaxLength + 1);

        // Act
        var result = Quote.Create("Seneca", text, clock);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().StartWith("Text");
    }

    [Fact]
    public void Create_AuthorAndTextAtMaxLength_Succeeds()
    {
        // Arrange
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var author = new string('a', Quote.AuthorMaxLength);
        var text = new string('t', Quote.TextMaxLength);

        // Act
        var result = Quote.Create(author, text, clock);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Author.Should().HaveLength(Quote.AuthorMaxLength);
        result.Value.Text.Should().HaveLength(Quote.TextMaxLength);
    }
}
