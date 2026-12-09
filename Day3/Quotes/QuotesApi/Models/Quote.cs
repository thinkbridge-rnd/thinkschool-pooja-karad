using QuotesApi.Domain;
using QuotesApi.Services;

namespace QuotesApi.Models;

/// <summary>
/// Rich entity: a quote can only be created valid, its text never changes,
/// and it is soft-deleted rather than removed.
/// </summary>
public class Quote
{
    public const int TextMaxLength = 1000;
    public const int AuthorMaxLength = 200;

    public int Id { get; private set; }

    public string Author { get; private set; } = string.Empty;

    public string Text { get; private set; } = string.Empty;

    public DateTime CreatedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    // The "sub" of the user who created the quote. Null for quotes created before
    // ownership was recorded; nobody owns those, so nobody can delete them.
    public string? CreatedBy { get; private set; }

    // Used by EF Core when loading from the database.
    private Quote()
    {
    }

    public static Result<Quote> Create(
        string? author, string? text, IClock clock, string? createdBy = null)
    {
        var trimmedAuthor = author?.Trim() ?? string.Empty;
        var trimmedText = text?.Trim() ?? string.Empty;

        if (trimmedAuthor.Length is < 1 or > AuthorMaxLength)
            return Result<Quote>.Fail(
                $"Author must be between 1 and {AuthorMaxLength} characters.");

        if (trimmedText.Length is < 1 or > TextMaxLength)
            return Result<Quote>.Fail(
                $"Text must be between 1 and {TextMaxLength} characters.");

        return Result<Quote>.Ok(new Quote
        {
            Author = trimmedAuthor,
            Text = trimmedText,
            CreatedAt = clock.UtcNow.UtcDateTime,
            CreatedBy = createdBy
        });
    }

    // Soft delete is the only change allowed after creation. Deleting twice is harmless.
    public void Delete() => IsDeleted = true;

    public bool IsOwnedBy(string? userId) =>
        CreatedBy is not null && userId is not null && CreatedBy == userId;
}
