using FluentAssertions;
using QuotesApi.Models;
using QuotesApi.Services;

namespace QuotesApi.Tests.Domain;

/// <summary>
/// The Quote entity's invariants. Pure in-memory tests: no DbContext, no setup.
/// </summary>
public class QuoteTests
{
    private static readonly IClock Clock = new StubClock();

    [Fact]
    public void Valid_input_creates_a_trimmed_quote_stamped_by_the_clock()
    {
        var result = Quote.Create("  Ada  ", "  Hello  ", Clock);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Author.Should().Be("Ada");
        result.Value.Text.Should().Be("Hello");
        result.Value.CreatedAt.Should().Be(Clock.UtcNow.UtcDateTime);
    }

    [Fact]
    public void Empty_text_fails()
    {
        var result = Quote.Create("Ada", "   ", Clock);

        result.Error.Should().StartWith("Text must be between");
    }

    [Fact]
    public void Text_longer_than_1000_chars_fails()
    {
        var result = Quote.Create("Ada", new string('a', Quote.TextMaxLength + 1), Clock);

        result.Error.Should().StartWith("Text must be between");
    }

    [Fact]
    public void Text_of_exactly_1000_chars_is_allowed()
    {
        var result = Quote.Create("Ada", new string('a', Quote.TextMaxLength), Clock);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Empty_author_fails()
    {
        var result = Quote.Create("", "Hello", Clock);

        result.Error.Should().StartWith("Author must be between");
    }

    [Fact]
    public void Author_longer_than_200_chars_fails()
    {
        var result = Quote.Create(new string('a', Quote.AuthorMaxLength + 1), "Hello", Clock);

        result.Error.Should().StartWith("Author must be between");
    }

    [Fact]
    public void Author_of_exactly_200_chars_is_allowed()
    {
        var result = Quote.Create(new string('a', Quote.AuthorMaxLength), "Hello", Clock);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Delete_marks_the_quote_as_deleted()
    {
        var quote = Quote.Create("Ada", "Hello", Clock).Value!;

        quote.Delete();

        quote.IsDeleted.Should().BeTrue();
    }

    [Fact]
    public void Deleting_twice_is_harmless()
    {
        var quote = Quote.Create("Ada", "Hello", Clock).Value!;

        quote.Delete();
        var act = () => quote.Delete();

        act.Should().NotThrow();
    }

    private sealed class StubClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
