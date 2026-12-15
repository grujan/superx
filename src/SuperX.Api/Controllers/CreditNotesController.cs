using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Billing;
using SuperX.Application.Contracts;

namespace SuperX.Api.Controllers;

[Route("api/credit-notes")]
public sealed class CreditNotesController(BillingService billing) : ApiController
{
    [HttpGet]
    public Task<IReadOnlyList<CreditNoteDto>> List(Guid? invoiceId, Guid? clientId, CancellationToken ct) =>
        billing.ListCreditNotesAsync(invoiceId, clientId, ct);
}
