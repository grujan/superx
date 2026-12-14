using System.Globalization;

namespace SuperX.Domain.Common;

/// <summary>A VAT rate stored as a fraction: 0.20 means 20%.</summary>
public readonly record struct VatRate
{
    public VatRate(decimal value)
    {
        if (value is < 0m or >= 1m)
        {
            throw new DomainException("vat.invalid_rate", "VAT rate must be between 0 and 1 (for example 0.20 for 20%).");
        }

        Value = value;
    }

    public decimal Value { get; }

    public static VatRate Standard { get; } = new(0.20m);
    public static VatRate Reduced { get; } = new(0.10m);
    public static VatRate Exempt { get; } = new(0m);

    /// <summary>The VAT owed on a net amount.</summary>
    public Money Of(Money net) => net * Value;

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Value * 100:0.##}%");
}
