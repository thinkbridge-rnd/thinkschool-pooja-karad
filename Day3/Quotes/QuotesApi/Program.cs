using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Authorization;
using QuotesApi.Data;
using QuotesApi.Extensions;
using QuotesApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Register database and repository services
builder.Services.AddInfrastructure(builder.Configuration);

// JWT options, authentication and authorization
builder.Services.AddJwtAuth(builder.Configuration);

// Authorization policies: endpoints name a rule, not a role.
builder.Services.AddAuthorization(options =>
{
    // Claim-based: the token must grant the quotes.write scope.
    options.AddPolicy(Policies.CanEditQuotes, policy =>
        policy.RequireClaim("scope", "quotes.write"));

    // Custom requirement: only the quote's creator may delete it (QuoteOwnerHandler).
    options.AddPolicy(Policies.CanDeleteOwnQuote, policy =>
        policy.AddRequirements(new QuoteOwnerRequirement()));
});

// Scoped, because the handler uses the request's repository and DbContext.
builder.Services.AddScoped<IAuthorizationHandler, QuoteOwnerHandler>();

var app = builder.Build();

// Global exception handling
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Read the bearer token, then enforce RequireAuthorization() on endpoints
app.UseAuthentication();
app.UseAuthorization();

// Apply database migrations at startup
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider
        .GetRequiredService<QuotesDbContext>();

    // Startup has no request, so use the app's shutdown token.
    await dbContext.Database.MigrateAsync(app.Lifetime.ApplicationStopping);

    if (app.Environment.IsDevelopment())
    {
        await DemoUserSeeder.SeedAsync(
            dbContext,
            app.Configuration,
            app.Logger,
            app.Lifetime.ApplicationStopping);
    }
}

// Register API endpoints
app.MapAuthEndpoints();
app.MapQuoteEndpoints();
app.MapCollectionEndpoints();

app.Run();

// Lets the test project start the app with WebApplicationFactory<Program>.
public partial class Program { }
