using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Contracts;
using SuperX.Application.Inventory;
using SuperX.Application.Users;

namespace SuperX.Api.Controllers;

[Route("api/stock")]
[Authorize(Policy = Permission.ManageStock)]
public sealed class StockController(InventoryService inventory) : ApiController
{
    /// <summary>Stock levels per article. <c>lowOnly</c> lists only articles at or below their reorder level.</summary>
    [HttpGet]
    public Task<IReadOnlyList<StockDto>> List(CancellationToken ct, bool lowOnly = false) =>
        inventory.ListAsync(lowOnly, ct);

    /// <summary>
    /// The full stock report, streamed: ASP.NET Core writes each row to the response as it is
    /// produced instead of building the whole list in memory first.
    /// </summary>
    [HttpGet("report")]
    public IAsyncEnumerable<StockDto> Report(CancellationToken ct) => inventory.StreamReportAsync(ct);

    /// <summary>Adds received goods to stock.</summary>
    [HttpPost("{articleId:guid}/restock")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StockDto> Restock(Guid articleId, RestockRequest request, CancellationToken ct) =>
        inventory.RestockAsync(articleId, request.Quantity, request.Reference, ct);
}
