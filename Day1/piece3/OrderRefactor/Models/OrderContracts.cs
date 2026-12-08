namespace OrderRefactor.Models;

public sealed record CreateOrderRequest
{
    public string? CustomerName { get; init; }
    public string? Email { get; init; }
    public string? ShippingAddress { get; init; }
    public string? ShippingMethod { get; init; }
    public string? State { get; init; }
    public string? CouponCode { get; init; }
    public bool IsPriorityCustomer { get; init; }
    public List<CreateOrderItemRequest?>? Items { get; init; }
}

public sealed record CreateOrderItemRequest
{
    public int ProductId { get; init; }
    public int Quantity { get; init; }
}

public sealed record OrderItemResponse(
    int ProductId, string? ProductName, int Quantity, decimal UnitPrice, decimal LineTotal);

public sealed record OrderResponse(
    bool Success, int OrderId, string Customer, string? Email, string Status,
    decimal Subtotal, decimal Discount, decimal Tax, decimal Shipping, decimal Total,
    IReadOnlyList<OrderItemResponse> Items, IReadOnlyList<string> Messages, DateTime Created);

public sealed record OrderError(string Message);
