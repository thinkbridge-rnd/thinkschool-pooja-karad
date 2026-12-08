using System.ComponentModel.DataAnnotations;
using QuotesApi.Models;
using QuotesApi.Repositories;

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

        // POST: Create a quote
        group.MapPost("/", async (
            CreateQuoteRequest request,
            IQuoteRepository repository,
            CancellationToken cancellationToken) =>
        {
            var errors = new Dictionary<string, string[]>();
            var validationResults = new List<ValidationResult>();

            var isValid = Validator.TryValidateObject(
                request,
                new ValidationContext(request),
                validationResults,
                validateAllProperties: true);

            if (!isValid)
            {
                foreach (var error in validationResults)
                {
                    var member = error.MemberNames.FirstOrDefault()
                        ?? "request";

                    errors[member] = [error.ErrorMessage ?? "Invalid value."];
                }

                return Results.ValidationProblem(errors);
            }

            var quote = new Quote
            {
                Author = request.Author.Trim(),
                Text = request.Text.Trim()
            };

            var created = await repository.AddAsync(
                quote, cancellationToken);

            return Results.Created(
                $"/api/quotes/{created.Id}", created);
        });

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

        // DELETE: Delete a quote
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
        });

        return app;
    }
}

public class CreateQuoteRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Author { get; set; } = string.Empty;

    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string Text { get; set; } = string.Empty;
}