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

    await dbContext.Database.MigrateAsync();
}

// Register API endpoints
app.MapQuoteEndpoints();
app.MapCollectionEndpoints();

app.Run();
