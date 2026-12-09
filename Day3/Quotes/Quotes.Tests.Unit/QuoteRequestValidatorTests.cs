using QuotesApi.Extensions;
using QuotesApi.Services;

namespace Quotes.Tests.Unit;

// Unreachable branches: the validator falls back to "request" when an error has no
// member name and to "Invalid value." when it has no message. [Required] always sets
// both, so no CreateQuoteRequest can reach those fallbacks.
public class QuoteRequestValidatorTests
{
    [Fact]
    public void Validate_AuthorAndTextPresent_ReturnsNoErrors()
    {
        // Arrange
        var sut = new QuoteRequestValidator();
        var request = new CreateQuoteRequest { Author = "Seneca", Text = "Luck is preparation." };

        // Act
        var errors = sut.Validate(request);

        // Assert
        errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_AuthorEmptyOrWhitespace_ReturnsAuthorError(string author)
    {
        // Arrange
        var sut = new QuoteRequestValidator();
        var request = new CreateQuoteRequest { Author = author, Text = "Luck is preparation." };

        // Act
        var errors = sut.Validate(request);

        // Assert
        errors.Should().ContainSingle()
            .Which.Key.Should().Be(nameof(CreateQuoteRequest.Author));
    }

    [Fact]
    public void Validate_TextMissing_ReturnsTextError()
    {
        // Arrange
        var sut = new QuoteRequestValidator();
        var request = new CreateQuoteRequest { Author = "Seneca", Text = null! };

        // Act
        var errors = sut.Validate(request);

        // Assert
        errors.Should().ContainSingle()
            .Which.Key.Should().Be(nameof(CreateQuoteRequest.Text));
    }

    [Fact]
    public void Validate_AuthorAndTextMissing_ReturnsOneErrorPerField()
    {
        // Arrange
        var sut = new QuoteRequestValidator();
        var request = new CreateQuoteRequest { Author = "", Text = "" };

        // Act
        var errors = sut.Validate(request);

        // Assert
        errors.Keys.Should().BeEquivalentTo(
            [nameof(CreateQuoteRequest.Author), nameof(CreateQuoteRequest.Text)]);
        errors.Values.Should().AllSatisfy(messages => messages.Should().ContainSingle());
    }
}
