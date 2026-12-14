using SuperX.Domain.Billing;
using SuperX.Domain.Catalog;
using SuperX.Domain.Common;
using SuperX.Domain.Inventory;
using SuperX.Domain.Ordering;

namespace SuperX.Application.Contracts;

// Data transfer objects: what the outside world (console, API, Angular) sees. They never
// expose domain entities directly, so the domain can change without breaking clients.

public sealed record AddressDto(string Street, string City, string PostalCode, string Country)
{
    public Address ToDomain() => new(Street, City, PostalCode, Country);
}

public sealed record CreateArticleRequest(
    string Sku,
    string Name,
    decimal Price,
    decimal VatRate,
    Guid CategoryId,
    int ReorderLevel = 5,
    string? Description = null);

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

public sealed record RegisterIndividualRequest(string Name, string Email, AddressDto Address);

public sealed record RegisterCompanyRequest(
    string Name,
    string Email,
    AddressDto Address,
    string VatNumber,
    int PaymentTermDays,
    decimal CreditLimit);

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
    OrderStatus Status,
    DateTimeOffset PlacedAt,
    decimal Net,
    decimal Vat,
    decimal Total,
    IReadOnlyList<OrderLineDto> Lines)
{
    public static OrderDto From(Order order)
    {
        var totals = order.Totals;
        return new OrderDto(
            order.Id,
            order.Number,
            order.ClientId,
            order.Status,
            order.PlacedAt,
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

public sealed record InvoiceLineDto(Guid Id, string Sku, string Name, int Quantity, int CreditedQuantity, decimal UnitPrice, decimal LineTotal);

public sealed record InvoiceDto(
    Guid Id,
    string Number,
    string OrderNumber,
    Guid ClientId,
    string ClientName,
    InvoiceStatus Status,
    DateTimeOffset IssuedAt,
    DateOnly DueDate,
    decimal Total,
    decimal Paid,
    decimal Credited,
    decimal AmountDue,
    decimal RefundDue,
    IReadOnlyList<InvoiceLineDto> Lines)
{
    public static InvoiceDto From(Invoice invoice) => new(
        invoice.Id,
        invoice.Number,
        invoice.OrderNumber,
        invoice.ClientId,
        invoice.ClientName,
        invoice.Status,
        invoice.IssuedAt,
        invoice.DueDate,
        invoice.Total.Amount,
        invoice.PaidAmount.Amount,
        invoice.CreditedAmount.Amount,
        invoice.AmountDue.Amount,
        invoice.RefundDue.Amount,
        [.. invoice.Lines.Select(l => new InvoiceLineDto(l.Id, l.Sku, l.Name, l.Quantity, l.CreditedQuantity, l.UnitPrice.Amount, l.Gross.Amount))]);
}

public sealed record CreditNoteLineRequest(Guid InvoiceLineId, int Quantity);

public sealed record IssueCreditNoteRequest(
    Guid InvoiceId,
    IReadOnlyList<CreditNoteLineRequest> Lines,
    string Reason,
    bool ReturnToStock);

public sealed record CreditNoteDto(Guid Id, string Number, string InvoiceNumber, string Reason, DateTimeOffset IssuedAt, decimal Total)
{
    public static CreditNoteDto From(CreditNote note) =>
        new(note.Id, note.Number, note.InvoiceNumber, note.Reason, note.IssuedAt, note.Totals.Gross.Amount);
}

public sealed record StockDto(Guid ArticleId, string Sku, int OnHand, int Reserved, int Available, int ReorderLevel, bool IsLow)
{
    public static StockDto From(StockItem item) =>
        new(item.ArticleId, item.Sku, item.OnHand, item.Reserved, item.Available, item.ReorderLevel, item.IsLow);
}
