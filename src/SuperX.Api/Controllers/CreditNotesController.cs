using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Billing;
using SuperX.Application.Contracts;
using SuperX.Application.Users;

namespace SuperX.Api.Controllers;

[Route("api/credit-notes")]
[Authorize(Policy = Permission.ManageBilling)]
public sealed class CreditNotesController(BillingService billing, BillingDocuments documents) : ApiController
{
    [HttpGet]
    public Task<IReadOnlyList<CreditNoteDto>> List(Guid? invoiceId, Guid? clientId, CancellationToken ct) =>
        billing.ListCreditNotesAsync(invoiceId, clientId, ct);

    /// <summary>The credit note as a PDF file.</summary>
    [HttpGet("{id:guid}/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, BillingDocuments.PdfContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<FileContentResult> Pdf(Guid id, CancellationToken ct) =>
        Download(await documents.CreditNotePdfAsync(id, ct: ct));
}
