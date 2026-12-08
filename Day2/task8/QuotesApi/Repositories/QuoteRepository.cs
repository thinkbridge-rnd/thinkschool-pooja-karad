using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;
using QuotesApi.Services;

namespace QuotesApi.Repositories;

public class QuoteRepository : IQuoteRepository
{
    private readonly QuotesDbContext _context;
    private readonly ILogger<QuoteRepository> _logger;
    private readonly IClock _clock;

    public QuoteRepository(
        QuotesDbContext context,
        ILogger<QuoteRepository> logger,
        IClock clock)
    {
        _context = context;
        _logger = logger;
        _clock = clock;
    }

    public async Task<(IReadOnlyList<Quote> Items, int TotalCount)>
        GetPagedAsync(int page, int size, CancellationToken cancellationToken)
    {
        var query = _context.Quotes.AsNoTracking();

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(q => q.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Retrieved {Count} quotes from page {Page}",
            items.Count, page);

        return (items, totalCount);
    }

    public async Task<Quote?> GetByIdAsync(
        int id, CancellationToken cancellationToken)
    {
        return await _context.Quotes
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);
    }

    public async Task<Quote> AddAsync(
        Quote quote, CancellationToken cancellationToken)
    {
        quote.CreatedAt = _clock.UtcNow.UtcDateTime;

        _context.Quotes.Add(quote);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created quote with ID {QuoteId}", quote.Id);

        return quote;
    }

    public async Task<bool> DeleteAsync(
        int id, CancellationToken cancellationToken)
    {
        var quote = await _context.Quotes
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);

        if (quote is null)
            return false;

        _context.Quotes.Remove(quote);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Deleted quote with ID {QuoteId}", id);

        return true;
    }
}