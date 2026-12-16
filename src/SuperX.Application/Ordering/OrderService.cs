using SuperX.Application.Abstractions;
using SuperX.Application.Billing;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Billing;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Inventory;
using SuperX.Domain.Ordering;

namespace SuperX.Application.Ordering;

/// <summary>Back-office work on orders: confirm (and invoice), ship, cancel.</summary>
public sealed class OrderService(
    IRepository<Order> orders,
    IRepository<Client> clients,
    IRepository<Invoice> invoices,
    IRepository<CreditNote> creditNotes,
    IRepository<StockItem> stock,
    IDocumentNumberGenerator numbers,
    PaymentProcessor payments,
    IUnitOfWork unitOfWork,
    TimeProvider time)
{
    public async Task<PagedResult<OrderDto>> ListAsync(
        OrderStatus? status = null,
        Guid? clientId = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await orders.PageAsync(
            o => (status == null || o.Status == status) && (clientId == null || o.ClientId == clientId),
            o => o.PlacedAt,
            descending: true,
            page,
            pageSize,
            ct);

        var clientIds = result.Items.Select(o => o.ClientId).Distinct().ToList();
        var names = (await clients.ListAsync(c => clientIds.Contains(c.Id), ct)).ToDictionary(c => c.Id, c => c.Name);

        return result.Map(o => OrderDto.From(o, names.GetValueOrDefault(o.ClientId, "?")));
    }

    public async Task<OrderDto> GetAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await orders.GetRequiredAsync(orderId, ct);
        var client = await clients.GetByIdAsync(order.ClientId, ct);
        return OrderDto.From(order, client?.Name ?? "?");
    }

    /// <summary>
    /// Confirms the order and issues its invoice. Companies must stay within their credit limit;
    /// card clients are charged straight away.
    /// </summary>
    public async Task<ConfirmOrderResult> ConfirmAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await orders.GetRequiredAsync(orderId, ct);
        var client = await clients.GetRequiredAsync(order.ClientId, ct);

        if (client.PaysOnInvoice)
        {
            var unpaid = await invoices.ListAsync(
                i => i.ClientId == client.Id && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid),
                ct);
            client.EnsureCreditAvailable(unpaid.Sum(i => i.AmountDue), order.Totals.Gross);
        }

        var now = time.GetUtcNow();
        order.Confirm(now);
        var invoice = Invoice.Issue(await numbers.NextAsync(DocumentType.Invoice, now, ct), order, client, now);
        await invoices.AddAsync(invoice, ct);
        await unitOfWork.SaveChangesAsync(ct);

        // The invoice is saved first. If the card is declined, it simply stays open and the client
        // pays it like any other invoice.
        await payments.TryChargeCardAsync(invoice, ct);

        return new ConfirmOrderResult(order.Number, invoice.Id, invoice.Number, invoice.Status, invoice.AmountDue.Amount, invoice.DueDate);
    }

    public async Task ShipAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await orders.GetRequiredAsync(orderId, ct);
        var stockByArticle = await stock.GetForArticlesAsync(order.Lines.Select(l => l.ArticleId), ct);

        var now = time.GetUtcNow();
        order.Ship(now);
        foreach (var line in order.Lines)
        {
            stockByArticle[line.ArticleId].Ship(line.Quantity, order.Number, now);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Cancels an order that has not shipped yet. The reserved stock is released and, if the order
    /// was already invoiced, a credit note reverses the invoice (refunding a card payment).
    /// </summary>
    public async Task<CreditNoteDto?> CancelAsync(Guid orderId, string reason, CancellationToken ct = default)
    {
        var order = await orders.GetRequiredAsync(orderId, ct);
        var stockByArticle = await stock.GetForArticlesAsync(order.Lines.Select(l => l.ArticleId), ct);

        var now = time.GetUtcNow();
        order.Cancel(reason, now);
        foreach (var line in order.Lines)
        {
            stockByArticle[line.ArticleId].Release(line.Quantity, order.Number, now);
        }

        var invoice = await invoices.FirstOrDefaultAsync(i => i.OrderId == order.Id, ct);
        CreditNote? creditNote = null;
        if (invoice is not null)
        {
            var number = await numbers.NextAsync(DocumentType.CreditNote, now, ct);
            creditNote = invoice.CreditRemaining(number, $"Order {order.Number} cancelled: {order.CancellationReason}", now);
            await creditNotes.AddAsync(creditNote, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);

        if (invoice is not null)
        {
            await payments.TryRefundCardAsync(invoice, ct);
        }

        return creditNote is null ? null : CreditNoteDto.From(creditNote);
    }
}
