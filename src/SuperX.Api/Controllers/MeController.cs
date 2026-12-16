using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Api.Security;
using SuperX.Application.Billing;
using SuperX.Application.Contracts;
using SuperX.Application.Ordering;
using SuperX.Application.Users;
using SuperX.Domain.Billing;
using SuperX.Domain.Ordering;

namespace SuperX.Api.Controllers;

/// <summary>
/// The signed-in user. A customer only ever sees their own client's data: the client comes from
/// the access token, never from the URL, so there is no id to swap for someone else's.
/// </summary>
[Route("api/me")]
public sealed class MeController(AuthService auth, OrderService orders, BillingService billing) : ApiController
{
    /// <summary>The account, its permissions and, for a customer, the client it shops for.</summary>
    [HttpGet]
    public Task<ProfileDto> Get(CancellationToken ct) => auth.GetProfileAsync(User.UserId(), ct);

    /// <summary>The customer's orders, newest first.</summary>
    [HttpGet("orders")]
    [Authorize(Policy = SecuritySetup.CustomerPolicy)]
    public Task<PagedResult<OrderDto>> Orders(OrderStatus? status, CancellationToken ct, int page = 1, int pageSize = 20) =>
        orders.ListAsync(status, User.ClientId(), page, pageSize, ct);

    /// <summary>The customer's invoices, newest first.</summary>
    [HttpGet("invoices")]
    [Authorize(Policy = SecuritySetup.CustomerPolicy)]
    public Task<PagedResult<InvoiceDto>> Invoices(InvoiceStatus? status, CancellationToken ct, int page = 1, int pageSize = 20) =>
        billing.ListInvoicesAsync(User.ClientId(), status, overdueOnly: false, page, pageSize, ct);

    [HttpGet("credit-notes")]
    [Authorize(Policy = SecuritySetup.CustomerPolicy)]
    public Task<IReadOnlyList<CreditNoteDto>> CreditNotes(CancellationToken ct) =>
        billing.ListCreditNotesAsync(invoiceId: null, User.ClientId(), ct);
}
