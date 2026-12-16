using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Contracts;
using SuperX.Application.Ordering;
using SuperX.Application.Users;
using SuperX.Domain.Ordering;

namespace SuperX.Api.Controllers;

[Route("api/orders")]
[Authorize(Policy = Permission.ViewOrders)]
public sealed class OrdersController(OrderService orders) : ApiController
{
    /// <summary>Orders, newest first. Filter by status and/or client.</summary>
    [HttpGet]
    public Task<PagedResult<OrderDto>> List(
        OrderStatus? status,
        Guid? clientId,
        CancellationToken ct,
        int page = 1,
        int pageSize = 20) =>
        orders.ListAsync(status, clientId, page, pageSize, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<OrderDto> Get(Guid id, CancellationToken ct) => orders.GetAsync(id, ct);

    /// <summary>
    /// Confirms a pending order and issues its invoice. Card clients are charged immediately;
    /// companies must stay within their credit limit.
    /// </summary>
    [HttpPost("{id:guid}/confirm")]
    [Authorize(Policy = Permission.ProcessOrders)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ConfirmOrderResult> Confirm(Guid id, CancellationToken ct) => orders.ConfirmAsync(id, ct);

    /// <summary>Ships a confirmed order: the reserved stock leaves the warehouse.</summary>
    [HttpPost("{id:guid}/ship")]
    [Authorize(Policy = Permission.ShipOrders)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Ship(Guid id, CancellationToken ct)
    {
        await orders.ShipAsync(id, ct);
        return NoContent();
    }

    /// <summary>
    /// Cancels an order that has not shipped. Releases the stock and, if it was invoiced, returns
    /// the credit note that reverses the invoice.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Permission.ProcessOrders)]
    [ProducesResponseType<CreditNoteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancelOrderRequest request, CancellationToken ct)
    {
        var creditNote = await orders.CancelAsync(id, request.Reason, ct);
        return creditNote is null ? NoContent() : Ok(creditNote);
    }
}
