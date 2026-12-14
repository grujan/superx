using SuperX.Domain.Common;

namespace SuperX.Domain.Billing;

/// <summary>
/// Reverses part or all of an invoice. Created only through <see cref="Invoice.IssueCreditNote"/>,
/// so the invoice can check that nothing is credited twice.
/// </summary>
public sealed class CreditNote : AggregateRoot
{
    private readonly List<CreditNoteLine> _lines = [];

    private CreditNote()
    {
        Number = string.Empty;
        InvoiceNumber = string.Empty;
        Reason = string.Empty;
    }

    internal CreditNote(
        string number,
        Invoice invoice,
        IEnumerable<(InvoiceLine Line, int Quantity)> lines,
        string reason,
        DateTimeOffset issuedAt)
    {
        Number = Ensure.NotEmpty(number, "Credit note number", 32);
        Reason = Ensure.NotEmpty(reason, "Credit reason", 1000);
        InvoiceId = invoice.Id;
        InvoiceNumber = invoice.Number;
        ClientId = invoice.ClientId;
        IssuedAt = issuedAt;
        _lines.AddRange(lines.Select(l => new CreditNoteLine(l.Line, l.Quantity)));
    }

    public string Number { get; private set; }
    public Guid InvoiceId { get; private set; }
    public string InvoiceNumber { get; private set; }
    public Guid ClientId { get; private set; }
    public string Reason { get; private set; }
    public DateTimeOffset IssuedAt { get; private set; }

    public IReadOnlyList<CreditNoteLine> Lines => _lines.AsReadOnly();
    public DocumentTotals Totals => DocumentTotals.Of(_lines);
}

public sealed class CreditNoteLine : DocumentLine
{
    private CreditNoteLine()
    {
    }

    internal CreditNoteLine(InvoiceLine source, int quantity)
        : base(source.ArticleId, source.Sku, source.Name, source.UnitPrice, source.VatRate, quantity) =>
        InvoiceLineId = source.Id;

    public Guid InvoiceLineId { get; private set; }
}

public sealed record CreditNoteIssuedEvent(
    Guid CreditNoteId,
    string Number,
    Guid InvoiceId,
    string InvoiceNumber,
    Guid ClientId,
    Money Total,
    DateTimeOffset OccurredAt) : IDomainEvent;
