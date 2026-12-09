using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using QuotesApi.Authorization;
using QuotesApi.Models;
using QuotesApi.Repositories;
using QuotesApi.Services;

namespace QuotesApi.Extensions;

public static class EndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapQuoteEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/quotes");

        // GET: Retrieve paginated quotes
        group.MapGet("/", async (
            int page,
            int size,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (page < 1)
                errors["page"] = ["Page must be greater than 0."];

            if (size < 1 || size > 100)
                errors["size"] = ["Size must be between 1 and 100."];

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var result = await repository.GetPagedAsync(
                page, size, cancellationToken);

            return Results.Ok(new
            {
                result.Items,
                result.TotalCount,
                Page = page,
                Size = size
            });
        });

        // POST: Create a quote (requires the quotes.write scope)
        group.MapPost("/", async (
            CreateQuoteRequest request,
            ClaimsPrincipal user,
            IQuoteRequestValidator validator,
            IQuoteRepository repository,
            IClock clock,
            CancellationToken cancellationToken) =>
        {
            // Request shape only ([Required]); the business rules live in Quote.Create.
            var errors = validator.Validate(request);

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            // Record the creator, so the can-delete-own-quote policy can check ownership.
            var result = Quote.Create(
                request.Author, request.Text, clock, createdBy: user.FindFirst("sub")?.Value);

            if (!result.IsSuccess)
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Invalid quote.",
                    detail: result.Error);

            var created = await repository.AddAsync(
                result.Value!, cancellationToken);

            return Results.Created(
                $"/api/quotes/{created.Id}", created);
        })
        .RequireAuthorization(Policies.CanEditQuotes);

        // GET: Retrieve a quote by ID
        group.MapGet("/{id:int}", async (
            int id,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            var quote = await repository.GetByIdAsync(
                id, cancellationToken);

            return quote is null
                ? Results.NotFound()
                : Results.Ok(quote);
        });

        // DELETE: Soft-delete a quote (quotes.write scope, and only the quote's creator)
        group.MapDelete("/{id:int}", async (
            int id,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            var deleted = await repository.DeleteAsync(
                id, cancellationToken);

            return deleted
                ? Results.NoContent()
                : Results.NotFound();
        })
        .RequireAuthorization(Policies.CanEditQuotes, Policies.CanDeleteOwnQuote);

        return app;
    }
}

public class CreateQuoteRequest
{
    // Lengths are checked by Quote.Create, the single source of truth.
    [Required]
    public string Author { get; set; } = string.Empty;

    [Required]
    public string Text { get; set; } = string.Empty;
}