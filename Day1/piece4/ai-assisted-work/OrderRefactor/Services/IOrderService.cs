using OrderRefactor.Models;

namespace OrderRefactor.Services;

public sealed record OrderResult(OrderResponse? Response, string? Error, bool IsConflict = false);

public interface IOrderService
{
    Task<OrderResult> CreateAsync(CreateOrderRequest request, CancellationToken cancellationToken);
}
