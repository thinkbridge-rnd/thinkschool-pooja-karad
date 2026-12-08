using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Domain;

namespace QuotesApi.Repositories;

public class CollectionRepository : ICollectionRepository
{
    private readonly QuotesDbContext _context;
    private readonly ILogger<CollectionRepository> _logger;

    public CollectionRepository(
        QuotesDbContext context,
        ILogger<CollectionRepository> logger)
    {
        _context = context;
        _logger = logger;
    }

    // Owned items are loaded automatically with the collection.
    public async Task<Collection?> GetByIdAsync(
        int id, CancellationToken cancellationToken)
    {
        return await _context.Collections
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task AddAsync(
        Collection collection, CancellationToken cancellationToken)
    {
        _context.Collections.Add(collection);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created collection with ID {CollectionId}", collection.Id);
    }

    public async Task UpdateAsync(
        Collection collection, CancellationToken cancellationToken)
    {
        // Collections from GetByIdAsync are already tracked; attach only if not.
        if (_context.Entry(collection).State == EntityState.Detached)
            _context.Collections.Update(collection);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated collection with ID {CollectionId}", collection.Id);
    }

    public async Task<bool> DeleteAsync(
        int id, CancellationToken cancellationToken)
    {
        var collection = await GetByIdAsync(id, cancellationToken);

        if (collection is null)
            return false;

        _context.Collections.Remove(collection);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Deleted collection with ID {CollectionId}", id);

        return true;
    }
}
