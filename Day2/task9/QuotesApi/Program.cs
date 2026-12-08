using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Extensions;
using QuotesApi.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Register database and repository services
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Global exception handling
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Apply database migrations at startup
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider
        .GetRequiredService<QuotesDbContext>();

    // Startup has no request, so use the app's shutdown token.
    await dbContext.Database.MigrateAsync(app.Lifetime.ApplicationStopping);
}

// Register API endpoints
app.MapQuoteEndpoints();
app.MapCollectionEndpoints();

app.Run();

// Lets the test project start the app with WebApplicationFactory<Program>.
public partial class Program { }
