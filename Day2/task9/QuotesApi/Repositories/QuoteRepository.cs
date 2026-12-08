using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Models;

namespace QuotesApi.Repositories;

public class QuoteRepository : IQuoteRepository
{
    private readonly QuotesDbContext _context;
    private readonly ILogger<QuoteRepository> _logger;

    public QuoteRepository(
        QuotesDbContext context,
        ILogger<QuoteRepository> logger)
    {
        _context = context;
        _logger = logger;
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
        // CreatedAt is already set by Quote.Create.
        _context.Quotes.Add(quote);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created quote with ID {QuoteId}", quote.Id);

        return quote;
    }

    public async Task<bool> DeleteAsync(
        int id, CancellationToken cancellationToken)
    {
        // Deleted quotes are hidden by the query filter, so deleting twice returns false.
        var quote = await _context.Quotes
            .FirstOrDefaultAsync(q => q.Id == id, cancellationToken);

        if (quote is null)
            return false;

        // Soft delete: the row stays, so collections that hold this quote stay valid.
        quote.Delete();

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Soft-deleted quote with ID {QuoteId}", id);

        return true;
    }
}