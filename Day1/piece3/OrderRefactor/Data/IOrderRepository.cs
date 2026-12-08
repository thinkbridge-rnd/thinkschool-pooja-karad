using OrderRefactor.Models;

namespace OrderRefactor.Data;

public interface IOrderRepository
{
    Task<IReadOnlyList<Product>> GetProductsAsync(int[] ids, CancellationToken cancellationToken);
    Task<int> CountOrdersAsync(string email, CancellationToken cancellationToken);
    Task<bool> SaveAsync(Order order, IReadOnlyDictionary<int, int> quantities, CancellationToken cancellationToken);
}
