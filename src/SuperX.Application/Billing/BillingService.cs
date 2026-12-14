using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Billing;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Inventory;

namespace SuperX.Application.Billing;

public sealed class BillingService(
    IRepository<Invoice> invoices,
    IRepository<CreditNote> creditNotes,
    IRepository<Client> clients,
    IRepository<StockItem> stock,
    IDocumentNumberGenerator numbers,
    PaymentProcessor payments,
    INotificationSender notifications,
    IUnitOfWork unitOfWork,
    TimeProvider time)
{
    public async Task<IReadOnlyList<InvoiceDto>> ListInvoicesAsync(Guid? clientId = null, CancellationToken ct = default)
    {
        var list = await invoices.ListAsync(i => clientId == null || i.ClientId == clientId, ct);
        return [.. list.OrderByDescending(i => i.IssuedAt).Select(InvoiceDto.From)];
    }

    public async Task<InvoiceDto> GetInvoiceAsync(Guid invoiceId, CancellationToken ct = default) =>
        InvoiceDto.From(await invoices.GetRequiredAsync(invoiceId, ct));

    public async Task<IReadOnlyList<CreditNoteDto>> ListCreditNotesAsync(Guid? invoiceId = null, CancellationToken ct = default)
    {
        var list = await creditNotes.ListAsync(c => invoiceId == null || c.InvoiceId == invoiceId, ct);
        return [.. list.OrderByDescending(c => c.IssuedAt).Select(CreditNoteDto.From)];
    }

    /// <summary>Records a bank transfer received from a client.</summary>
    public async Task<InvoiceDto> RegisterBankPaymentAsync(Guid invoiceId, decimal amount, string reference, CancellationToken ct = default)
    {
        var invoice = await invoices.GetRequiredAsync(invoiceId, ct);
        invoice.RegisterPayment(Money.Eur(amount), PaymentMethod.BankTransfer, reference, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        return InvoiceDto.From(invoice);
    }

    /// <summary>
    /// Credits invoice lines, for example for returned goods. Returned goods can go back into stock,
    /// and anything the client already paid for the credited lines is refunded to their card.
    /// </summary>
    public async Task<CreditNoteDto> IssueCreditNoteAsync(IssueCreditNoteRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var invoice = await invoices.GetRequiredAsync(request.InvoiceId, ct);

        var now = time.GetUtcNow();
        var number = await numbers.NextAsync(DocumentType.CreditNote, now, ct);
        var creditNote = invoice.IssueCreditNote(
            number,
            [.. request.Lines.Select(l => new CreditLineRequest(l.InvoiceLineId, l.Quantity))],
            request.Reason,
            now);

        if (request.ReturnToStock)
        {
            var stockByArticle = await stock.GetForArticlesAsync(creditNote.Lines.Select(l => l.ArticleId), ct);
            foreach (var line in creditNote.Lines)
            {
                stockByArticle[line.ArticleId].Return(line.Quantity, creditNote.Number, now);
            }
        }

        await creditNotes.AddAsync(creditNote, ct);
        await unitOfWork.SaveChangesAsync(ct);

        await payments.TryRefundCardAsync(invoice, ct);
        return CreditNoteDto.From(creditNote);
    }

    /// <summary>Emails every client with an overdue invoice. Returns how many reminders were sent.</summary>
    public async Task<int> SendOverdueRemindersAsync(CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        var open = await invoices.ListAsync(
            i => i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid,
            ct);
        var overdue = open.Where(i => i.IsOverdue(now)).ToList();
        if (overdue.Count == 0)
        {
            return 0;
        }

        var clientIds = overdue.Select(i => i.ClientId).Distinct().ToList();
        var clientById = (await clients.ListAsync(c => clientIds.Contains(c.Id), ct)).ToDictionary(c => c.Id);

        // Each reminder is an independent I/O call, so start them all and wait for all of them,
        // instead of sending one after another.
        await Task.WhenAll(overdue.Select(invoice => notifications.SendAsync(
            new Notification(
                clientById[invoice.ClientId].Email.Value,
                $"Reminder: invoice {invoice.Number} is overdue",
                $"Invoice {invoice.Number} was due on {invoice.DueDate:yyyy-MM-dd}. {invoice.AmountDue} is still open."),
            ct)));

        return overdue.Count;
    }
}
