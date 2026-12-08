using Microsoft.AspNetCore.Mvc;
using OrderRefactor.Models;
using OrderRefactor.Services;

namespace OrderRefactor.Controllers;

[ApiController]
[Route("api/orders")]
public class OrderController(IOrderService service) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<OrderError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<OrderError>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderResponse>> CreateOrder(
        [FromBody] CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(request, cancellationToken);
        if (result.Response is not null)
            return Ok(result.Response);
        if (result.IsConflict)
            return Conflict(new OrderError(result.Error!));
        return BadRequest(new OrderError(result.Error!));
    }
}
