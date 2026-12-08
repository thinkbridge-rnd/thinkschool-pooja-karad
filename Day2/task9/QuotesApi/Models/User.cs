namespace QuotesApi.Models;

/// <summary>
/// A user who can log in. Only a BCrypt hash of the password is stored.
/// </summary>
public class User
{
    public const int EmailMaxLength = 256;

    public int Id { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    // Used by EF Core when loading from the database.
    private User()
    {
    }

    public static User Create(string email, string passwordHash) =>
        new() { Email = NormalizeEmail(email), PasswordHash = passwordHash };

    // Emails are compared case-insensitively, so they are stored trimmed and lowercase.
    public static string NormalizeEmail(string? email) =>
        (email ?? string.Empty).Trim().ToLowerInvariant();
}
