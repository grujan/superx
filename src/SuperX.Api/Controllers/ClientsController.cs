using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Clients;
using SuperX.Application.Contracts;
using SuperX.Application.Users;

namespace SuperX.Api.Controllers;

[Route("api/clients")]
[Authorize(Policy = Permission.ManageClients)]
public sealed class ClientsController(ClientService clients) : ApiController
{
    /// <summary>All clients, sorted by name.</summary>
    [HttpGet]
    public Task<IReadOnlyList<ClientDto>> List(CancellationToken ct) => clients.ListAsync(ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ClientDto> Get(Guid id, CancellationToken ct) => clients.GetAsync(id, ct);

    /// <summary>Registers a private person. They pay by card.</summary>
    [HttpPost("individuals")]
    [ProducesResponseType<ClientDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterIndividual(RegisterIndividualRequest request, CancellationToken ct)
    {
        var id = await clients.RegisterIndividualAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id }, await clients.GetAsync(id, ct));
    }

    /// <summary>Registers a company. It pays invoices by bank transfer, within its terms and credit limit.</summary>
    [HttpPost("companies")]
    [ProducesResponseType<ClientDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RegisterCompany(RegisterCompanyRequest request, CancellationToken ct)
    {
        var id = await clients.RegisterCompanyAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id }, await clients.GetAsync(id, ct));
    }

    /// <summary>Stops the client from placing new orders.</summary>
    [HttpPost("{id:guid}/block")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Block(Guid id, BlockClientRequest request, CancellationToken ct)
    {
        await clients.BlockAsync(id, request.Reason, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/unblock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unblock(Guid id, CancellationToken ct)
    {
        await clients.UnblockAsync(id, ct);
        return NoContent();
    }
}
