using Microsoft.EntityFrameworkCore;
using OrderRefactor.Models;

namespace OrderRefactor.Data;

public sealed class OrderRepository(OrderDbContext db) : IOrderRepository
{
    public async Task<IReadOnlyList<Product>> GetProductsAsync(int[] ids, CancellationToken cancellationToken) =>
        await db.Products.AsNoTracking().Where(product => ids.Contains(product.Id)).ToListAsync(cancellationToken);

    public Task<int> CountOrdersAsync(string email, CancellationToken cancellationToken) =>
        db.Orders.CountAsync(order => order.CustomerEmail == email, cancellationToken);

    public async Task<bool> SaveAsync(
        Order order, IReadOnlyDictionary<int, int> quantities, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        foreach (var (productId, quantity) in quantities.OrderBy(pair => pair.Key))
        {
            var updated = await db.Products
                .Where(product => product.Id == productId && product.IsActive && product.StockQuantity >= quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(product => product.StockQuantity, product => product.StockQuantity - quantity),
                    cancellationToken);
            if (updated != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
