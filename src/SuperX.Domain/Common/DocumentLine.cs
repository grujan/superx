namespace SuperX.Domain.Common;

/// <summary>
/// A priced line on a business document (order, invoice, credit note). It stores a snapshot of
/// the article at the time the document was created, so later price changes don't alter
/// documents that were already issued.
/// </summary>
public abstract class DocumentLine : Entity
{
    // For EF Core, which creates the object and then fills in the stored values.
    protected DocumentLine()
    {
        Sku = string.Empty;
        Name = string.Empty;
    }

    protected DocumentLine(Guid articleId, string sku, string name, Money unitPrice, VatRate vatRate, int quantity)
    {
        ArticleId = articleId;
        Sku = sku;
        Name = name;
        UnitPrice = unitPrice;
        VatRate = vatRate;
        Quantity = Ensure.Positive(quantity, "Quantity");
    }

    public Guid ArticleId { get; private set; }
    public string Sku { get; private set; }
    public string Name { get; private set; }
    public Money UnitPrice { get; private set; }
    public VatRate VatRate { get; private set; }
    public int Quantity { get; protected set; }

    public Money Net => UnitPrice * Quantity;
    public Money Vat => VatRate.Of(Net);
    public Money Gross => Net + Vat;
}

/// <summary>Net, VAT and gross totals of a document. VAT is rounded per line, then summed.</summary>
public sealed record DocumentTotals(Money Net, Money Vat, Money Gross)
{
    public static DocumentTotals Of(IEnumerable<DocumentLine> lines)
    {
        var list = lines.ToList();
        return new DocumentTotals(list.Sum(l => l.Net), list.Sum(l => l.Vat), list.Sum(l => l.Gross));
    }
}
