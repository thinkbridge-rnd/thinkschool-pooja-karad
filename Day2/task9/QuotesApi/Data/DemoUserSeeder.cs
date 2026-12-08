using Microsoft.EntityFrameworkCore;
using QuotesApi.Models;

namespace QuotesApi.Data;

/// <summary>
/// Development only: creates one user to log in with, since there is no register endpoint.
/// DemoUser:Email comes from appsettings.Development.json; DemoUser:Password from
/// user-secrets, so it is never committed.
/// </summary>
public static class DemoUserSeeder
{
    public static async Task SeedAsync(
        QuotesDbContext db,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var email = configuration["DemoUser:Email"];
        var password = configuration["DemoUser:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "Demo user not created: set DemoUser:Email and DemoUser:Password (user-secrets).");
            return;
        }

        var normalizedEmail = User.NormalizeEmail(email);

        if (await db.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken))
            return;

        db.Users.Add(User.Create(normalizedEmail, BCrypt.Net.BCrypt.HashPassword(password)));

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Demo user {Email} created.", normalizedEmail);
    }
}
