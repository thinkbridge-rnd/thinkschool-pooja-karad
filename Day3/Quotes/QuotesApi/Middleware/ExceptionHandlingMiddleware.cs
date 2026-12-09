using Microsoft.AspNetCore.Mvc;
using QuotesApi.Domain;

namespace QuotesApi.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
            // The client has gone, so it never sees this status. It is for logs
            // and metrics: a cancelled request is neither a success nor a 500.
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;

            _logger.LogInformation("Request was cancelled by the client.");
        }
        catch (DomainException exception) when (!context.Response.HasStarted)
        {
            _logger.LogWarning("Business rule violated: {Message}", exception.Message);

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/problem+json";

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Business rule violated.",
                Detail = exception.Message,
                Instance = context.Request.Path
            };

            await context.Response.WriteAsJsonAsync(
                problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "An unexpected error occurred.");

            if (context.Response.HasStarted)
                throw;

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "An unexpected error occurred.",
                Detail = "The server could not complete your request."
            };

            await context.Response.WriteAsJsonAsync(problem);
        }
    }
}