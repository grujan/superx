using SuperX.Application.Abstractions;
using SuperX.Application.Billing;
using SuperX.Application.Common;
using SuperX.Application.Events;
using SuperX.Domain.Billing;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Inventory;
using SuperX.Domain.Ordering;

namespace SuperX.Application.Notifications;

/// <summary>Base for handlers that tell a client something happened.</summary>
internal abstract class ClientNotificationHandler<TEvent>(IRepository<Client> clients, INotificationSender sender)
    : DomainEventHandler<TEvent>
    where TEvent : IDomainEvent
{
    protected async Task NotifyClientAsync(
        Guid clientId,
        string subject,
        string body,
        CancellationToken ct,
        DocumentFile? attachment = null)
    {
        var client = await clients.GetByIdAsync(clientId, ct) ?? throw new NotFoundException(nameof(Client), clientId);
        await sender.SendAsync(
            new Notification(client.Email.Value, subject, $"Dear {client.Name}, {body}")
            {
                Attachments = attachment is null ? [] : [attachment],
            },
            ct);
    }
}

internal sealed class OrderPlacedNotification(IRepository<Client> clients, INotificationSender sender)
    : ClientNotificationHandler<OrderPlacedEvent>(clients, sender)
{
    protected override Task HandleEventAsync(OrderPlacedEvent e, CancellationToken ct) =>
        NotifyClientAsync(e.ClientId, $"We received your order {e.Number}", $"your order of {e.Total} is waiting for confirmation.", ct);
}

internal sealed class InvoiceIssuedNotification(
    IRepository<Client> clients,
    INotificationSender sender,
    BillingDocuments documents)
    : ClientNotificationHandler<InvoiceIssuedEvent>(clients, sender)
{
    protected override async Task HandleEventAsync(InvoiceIssuedEvent e, CancellationToken ct) =>
        await NotifyClientAsync(
            e.ClientId,
            $"Invoice {e.Number}",
            e.PaymentMethod == PaymentMethod.Card
                ? $"{e.Total} will be charged to your card. Your invoice is attached."
                : $"please pay {e.Total} by {e.DueDate:yyyy-MM-dd}, quoting {e.Number}. Your invoice is attached.",
            ct,
            await documents.InvoicePdfAsync(e.InvoiceId, ct: ct));
}

internal sealed class InvoicePaidNotification(IRepository<Client> clients, INotificationSender sender)
    : ClientNotificationHandler<InvoicePaidEvent>(clients, sender)
{
    protected override Task HandleEventAsync(InvoicePaidEvent e, CancellationToken ct) =>
        NotifyClientAsync(e.ClientId, $"Payment received for {e.Number}", "thank you, your invoice is paid.", ct);
}

internal sealed class OrderShippedNotification(IRepository<Client> clients, INotificationSender sender)
    : ClientNotificationHandler<OrderShippedEvent>(clients, sender)
{
    protected override Task HandleEventAsync(OrderShippedEvent e, CancellationToken ct) =>
        NotifyClientAsync(e.ClientId, $"Order {e.Number} has shipped", "your order is on its way.", ct);
}

internal sealed class OrderCancelledNotification(IRepository<Client> clients, INotificationSender sender)
    : ClientNotificationHandler<OrderCancelledEvent>(clients, sender)
{
    protected override Task HandleEventAsync(OrderCancelledEvent e, CancellationToken ct) =>
        NotifyClientAsync(e.ClientId, $"Order {e.Number} was cancelled", $"reason: {e.Reason}", ct);
}

internal sealed class CreditNoteIssuedNotification(
    IRepository<Client> clients,
    INotificationSender sender,
    BillingDocuments documents)
    : ClientNotificationHandler<CreditNoteIssuedEvent>(clients, sender)
{
    protected override async Task HandleEventAsync(CreditNoteIssuedEvent e, CancellationToken ct) =>
        await NotifyClientAsync(
            e.ClientId,
            $"Credit note {e.Number}",
            $"we credited {e.Total} against invoice {e.InvoiceNumber}. Your credit note is attached.",
            ct,
            await documents.CreditNotePdfAsync(e.CreditNoteId, ct: ct));
}

internal sealed class StockLowAlert(INotificationSender sender) : DomainEventHandler<StockLowEvent>
{
    protected override Task HandleEventAsync(StockLowEvent e, CancellationToken ct) =>
        sender.SendAsync(
            new Notification(
                StaffMailboxes.Warehouse,
                $"Low stock: {e.Sku}",
                $"Only {e.Available} available (reorder level {e.ReorderLevel}). Please restock."),
            ct);
}
