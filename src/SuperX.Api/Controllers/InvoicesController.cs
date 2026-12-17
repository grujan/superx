using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Billing;
using SuperX.Application.Contracts;
using SuperX.Application.Users;
using SuperX.Domain.Billing;

namespace SuperX.Api.Controllers;

[Route("api/invoices")]
[Authorize(Policy = Permission.ManageBilling)]
public sealed class InvoicesController(BillingService billing, BillingDocuments documents) : ApiController
{
    /// <summary>Invoices, newest first. Filter by client, status, or overdue only.</summary>
    [HttpGet]
    public Task<PagedResult<InvoiceDto>> List(
        Guid? clientId,
        InvoiceStatus? status,
        CancellationToken ct,
        bool overdueOnly = false,
        int page = 1,
        int pageSize = 20) =>
        billing.ListInvoicesAsync(clientId, status, overdueOnly, page, pageSize, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<InvoiceDto> Get(Guid id, CancellationToken ct) => billing.GetInvoiceAsync(id, ct);

    /// <summary>The invoice as a PDF file.</summary>
    [HttpGet("{id:guid}/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, BillingDocuments.PdfContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<FileContentResult> Pdf(Guid id, CancellationToken ct) =>
        Download(await documents.InvoicePdfAsync(id, ct: ct));

    /// <summary>Records a bank transfer received for this invoice.</summary>
    [HttpPost("{id:guid}/payments")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<InvoiceDto> RegisterPayment(Guid id, RegisterPaymentRequest request, CancellationToken ct) =>
        billing.RegisterBankPaymentAsync(id, request.Amount, request.Reference, ct);

    /// <summary>
    /// Credits some invoice lines (e.g. returned goods). Optionally puts the goods back in stock;
    /// card payments for the credited amount are refunded automatically.
    /// </summary>
    [HttpPost("{id:guid}/credit-notes")]
    [ProducesResponseType<CreditNoteDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> IssueCreditNote(Guid id, IssueCreditNoteRequest request, CancellationToken ct)
    {
        var creditNote = await billing.IssueCreditNoteAsync(id, request, ct);
        return Created($"/api/credit-notes?invoiceId={id}", creditNote);
    }

    /// <summary>Emails a reminder for every overdue invoice.</summary>
    [HttpPost("overdue-reminders")]
    public async Task<OverdueRemindersResult> SendOverdueReminders(CancellationToken ct) =>
        new(await billing.SendOverdueRemindersAsync(ct));
}
