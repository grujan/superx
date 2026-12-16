using SuperX.Application.Users;
using SuperX.Domain.Billing;
using SuperX.Domain.Catalog;
using SuperX.Domain.Clients;
using SuperX.Domain.Inventory;
using SuperX.Domain.Ordering;
using SuperX.Domain.Users;

namespace SuperX.Application.Contracts;

// Output models: what the outside world (console, API, Angular) sees. Domain entities are never
// exposed directly, so the domain can change without breaking clients.

public sealed record CategoryDto(Guid Id, string Name)
{
    public static CategoryDto From(Category category) => new(category.Id, category.Name);
}

public sealed record ArticleDto(
    Guid Id,
    string Sku,
    string Name,
    string Description,
    decimal Price,
    decimal PriceWithVat,
    decimal VatRate,
    Guid CategoryId,
    bool IsActive,
    int Available)
{
    public static ArticleDto From(Article article, int available) => new(
        article.Id,
        article.Sku,
        article.Name,
        article.Description,
        article.Price.Amount,
        article.PriceWithVat.Amount,
        article.VatRate.Value,
        article.CategoryId,
        article.IsActive,
        available);
}

public sealed record ClientDto(
    Guid Id,
    string Name,
    string Email,
    AddressDto BillingAddress,
    string? VatNumber,
    PaymentMethod PaymentMethod,
    int PaymentTermDays,
    decimal CreditLimit,
    bool IsBlocked,
    string? BlockReason)
{
    public static ClientDto From(Client client) => new(
        client.Id,
        client.Name,
        client.Email.Value,
        new AddressDto(client.BillingAddress.Street, client.BillingAddress.City, client.BillingAddress.PostalCode, client.BillingAddress.Country),
        client.VatNumber,
        client.PaymentMethod,
        client.PaymentTermDays,
        client.CreditLimit.Amount,
        client.IsBlocked,
        client.BlockReason);
}

public sealed record CartLineDto(Guid ArticleId, string Sku, string Name, int Quantity, decimal UnitPrice, decimal LineTotal);

public sealed record CartDto(IReadOnlyList<CartLineDto> Lines, decimal Total)
{
    public static CartDto Empty { get; } = new([], 0m);
}

public sealed record OrderLineDto(Guid ArticleId, string Sku, string Name, int Quantity, decimal UnitPrice, decimal VatRate, decimal LineTotal);

public sealed record OrderDto(
    Guid Id,
    string Number,
    Guid ClientId,
    string ClientName,
    OrderStatus Status,
    DateTimeOffset PlacedAt,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? ShippedAt,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    decimal Net,
    decimal Vat,
    decimal Total,
    IReadOnlyList<OrderLineDto> Lines)
{
    public static OrderDto From(Order order, string clientName)
    {
        var totals = order.Totals;
        return new OrderDto(
            order.Id,
            order.Number,
            order.ClientId,
            clientName,
            order.Status,
            order.PlacedAt,
            order.ConfirmedAt,
            order.ShippedAt,
            order.CancelledAt,
            order.CancellationReason,
            totals.Net.Amount,
            totals.Vat.Amount,
            totals.Gross.Amount,
            [.. order.Lines.Select(l => new OrderLineDto(l.ArticleId, l.Sku, l.Name, l.Quantity, l.UnitPrice.Amount, l.VatRate.Value, l.Gross.Amount))]);
    }
}

public sealed record ConfirmOrderResult(
    string OrderNumber,
    Guid InvoiceId,
    string InvoiceNumber,
    InvoiceStatus InvoiceStatus,
    decimal AmountDue,
    DateOnly DueDate);

public sealed record InvoiceLineDto(Guid Id, string Sku, string Name, int Quantity, int CreditedQuantity, decimal UnitPrice, decimal VatRate, decimal LineTotal);

public sealed record PaymentDto(decimal Amount, PaymentMethod Method, string Reference, DateTimeOffset ReceivedAt, bool IsRefund);

public sealed record InvoiceDto(
    Guid Id,
    string Number,
    Guid OrderId,
    string OrderNumber,
    Guid ClientId,
    string ClientName,
    PaymentMethod PaymentMethod,
    InvoiceStatus Status,
    DateTimeOffset IssuedAt,
    DateOnly DueDate,
    bool IsOverdue,
    decimal Net,
    decimal Vat,
    decimal Total,
    decimal Paid,
    decimal Credited,
    decimal AmountDue,
    decimal RefundDue,
    IReadOnlyList<InvoiceLineDto> Lines,
    IReadOnlyList<PaymentDto> Payments)
{
    public static InvoiceDto From(Invoice invoice, DateTimeOffset now)
    {
        var totals = invoice.Totals;
        return new InvoiceDto(
            invoice.Id,
            invoice.Number,
            invoice.OrderId,
            invoice.OrderNumber,
            invoice.ClientId,
            invoice.ClientName,
            invoice.PaymentMethod,
            invoice.Status,
            invoice.IssuedAt,
            invoice.DueDate,
            invoice.IsOverdue(now),
            totals.Net.Amount,
            totals.Vat.Amount,
            totals.Gross.Amount,
            invoice.PaidAmount.Amount,
            invoice.CreditedAmount.Amount,
            invoice.AmountDue.Amount,
            invoice.RefundDue.Amount,
            [.. invoice.Lines.Select(l => new InvoiceLineDto(l.Id, l.Sku, l.Name, l.Quantity, l.CreditedQuantity, l.UnitPrice.Amount, l.VatRate.Value, l.Gross.Amount))],
            [.. invoice.Payments.OrderBy(p => p.ReceivedAt).Select(p => new PaymentDto(p.Amount.Amount, p.Method, p.Reference, p.ReceivedAt, p.IsRefund))]);
    }
}

public sealed record CreditNoteDto(
    Guid Id,
    string Number,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid ClientId,
    string Reason,
    DateTimeOffset IssuedAt,
    decimal Total)
{
    public static CreditNoteDto From(CreditNote note) =>
        new(note.Id, note.Number, note.InvoiceId, note.InvoiceNumber, note.ClientId, note.Reason, note.IssuedAt, note.Totals.Gross.Amount);
}

public sealed record StockDto(Guid ArticleId, string Sku, int OnHand, int Reserved, int Available, int ReorderLevel, bool IsLow)
{
    public static StockDto From(StockItem item) =>
        new(item.ArticleId, item.Sku, item.OnHand, item.Reserved, item.Available, item.ReorderLevel, item.IsLow);
}

public sealed record OverdueRemindersResult(int Sent);

public sealed record UserDto(
    Guid Id,
    string Email,
    string Name,
    UserRole Role,
    Guid? ClientId,
    bool IsActive,
    IReadOnlyList<string> Permissions)
{
    public static UserDto From(User user) => new(
        user.Id,
        user.Email.Value,
        user.Name,
        user.Role,
        user.ClientId,
        user.IsActive,
        RolePermissions.Of(user.Role));
}

/// <summary>The signed-in user, and for a customer the client they shop for.</summary>
public sealed record ProfileDto(UserDto User, ClientDto? Client);
