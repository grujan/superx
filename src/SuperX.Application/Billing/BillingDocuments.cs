using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Domain.Billing;

namespace SuperX.Application.Billing;

/// <summary>The PDF files of invoices and credit notes, for downloads and email attachments.</summary>
public sealed class BillingDocuments(IRepository<Invoice> invoices, IRepository<CreditNote> creditNotes, IPdfRenderer pdf)
{
    public const string PdfContentType = "application/pdf";

    /// <summary>
    /// The invoice as a PDF. With a <paramref name="clientId"/>, another client's invoice is "not
    /// found", so a customer can't even tell whether it exists.
    /// </summary>
    public async Task<DocumentFile> InvoicePdfAsync(Guid invoiceId, Guid? clientId = null, CancellationToken ct = default)
    {
        var invoice = await invoices.GetByIdAsync(invoiceId, ct);
        if (invoice is null || (clientId is not null && invoice.ClientId != clientId))
        {
            throw new NotFoundException(nameof(Invoice), invoiceId);
        }

        return new DocumentFile($"{invoice.Number}.pdf", PdfContentType, pdf.RenderInvoice(invoice));
    }

    /// <summary>The credit note as a PDF; <paramref name="clientId"/> works as for invoices.</summary>
    public async Task<DocumentFile> CreditNotePdfAsync(Guid creditNoteId, Guid? clientId = null, CancellationToken ct = default)
    {
        var creditNote = await creditNotes.GetByIdAsync(creditNoteId, ct);
        if (creditNote is null || (clientId is not null && creditNote.ClientId != clientId))
        {
            throw new NotFoundException(nameof(CreditNote), creditNoteId);
        }

        var invoice = await invoices.GetRequiredAsync(creditNote.InvoiceId, ct);
        return new DocumentFile($"{creditNote.Number}.pdf", PdfContentType, pdf.RenderCreditNote(creditNote, invoice));
    }
}
