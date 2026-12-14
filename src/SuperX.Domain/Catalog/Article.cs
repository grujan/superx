using System.Text.RegularExpressions;
using SuperX.Domain.Common;

namespace SuperX.Domain.Catalog;

/// <summary>Something the shop sells. Stock levels live in a separate aggregate (<c>StockItem</c>).</summary>
public sealed partial class Article : AggregateRoot
{
    private Article()
    {
        Sku = string.Empty;
        Name = string.Empty;
        Description = string.Empty;
    }

    public Article(string sku, string name, Money price, VatRate vatRate, Guid categoryId, string? description = null)
    {
        Sku = NormalizeSku(sku);
        Name = Ensure.NotEmpty(name, "Article name");
        Description = description?.Trim() ?? string.Empty;
        Price = Ensure.Positive(price, "Price");
        VatRate = vatRate;
        CategoryId = categoryId;
        IsActive = true;
    }

    public string Sku { get; private set; }
    public string Name { get; private set; }
    public string Description { get; private set; }

    /// <summary>Net price, without VAT.</summary>
    public Money Price { get; private set; }

    public VatRate VatRate { get; private set; }
    public Guid CategoryId { get; private set; }
    public bool IsActive { get; private set; }

    public Money PriceWithVat => Price + VatRate.Of(Price);

    public void ChangePrice(Money price) => Price = Ensure.Positive(price, "Price");

    public void UpdateDetails(string name, string? description)
    {
        Name = Ensure.NotEmpty(name, "Article name");
        Description = description?.Trim() ?? string.Empty;
    }

    public void MoveTo(Guid categoryId) => CategoryId = categoryId;

    /// <summary>Hidden from the shop. Existing orders and invoices are not affected.</summary>
    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    public static string NormalizeSku(string sku)
    {
        var normalized = sku?.Trim().ToUpperInvariant() ?? string.Empty;
        return SkuPattern().IsMatch(normalized)
            ? normalized
            : throw new DomainException("article.invalid_sku", "SKU must be 3-32 characters long and contain only letters, digits or '-'.");
    }

    // Source-generated at compile time: no runtime regex parsing.
    [GeneratedRegex("^[A-Z0-9-]{3,32}$")]
    private static partial Regex SkuPattern();
}
