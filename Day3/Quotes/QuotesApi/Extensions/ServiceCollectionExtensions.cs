using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Repositories;
using QuotesApi.Services;

namespace QuotesApi.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        // Singleton: one stateless instance for the app's life.
        services.AddSingleton<IClock, SystemClock>();

        // Scoped: one DbContext per HTTP request.
        // Database:Provider picks the engine. SQLite is the default (local dev, quotes.db);
        // SqlServer is used by the Testcontainers integration tests. Each has its own migrations.
        var provider = configuration["Database:Provider"] ?? "Sqlite";
        if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            // Code still asks for QuotesDbContext; it gets the SQL Server subclass.
            services.AddDbContext<QuotesDbContext, SqlServerQuotesDbContext>(options =>
                options.UseSqlServer(connectionString));
        }
        else
        {
            services.AddDbContext<QuotesDbContext>(options =>
                options.UseSqlite(connectionString));
        }

        // Scoped: repositories share the request's DbContext.
        services.AddScoped<IQuoteRepository, QuoteRepository>();
        services.AddScoped<ICollectionRepository, CollectionRepository>();

        // Scoped: uses the scoped repositories, so it lives for one request too.
        services.AddScoped<ICollectionService, CollectionService>();

        // Transient: stateless helper, new instance each time it is resolved.
        services.AddTransient<IQuoteRequestValidator, QuoteRequestValidator>();

        return services;
    }
}