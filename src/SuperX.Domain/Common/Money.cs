using System.Globalization;

namespace SuperX.Domain.Common;

/// <summary>
/// An amount in a currency. It is a value object: immutable, compared by value, and always
/// rounded to two decimals so totals never drift by fractions of a cent.
/// </summary>
public readonly record struct Money
{
    public const string DefaultCurrency = "EUR";

    // Null only for default(Money); the Currency property maps that to EUR.
    private readonly string? _currency;

    public Money(decimal amount, string currency = DefaultCurrency)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
        {
            throw new DomainException("money.invalid_currency", $"'{currency}' is not a valid ISO currency code.");
        }

        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        _currency = currency.Trim().ToUpperInvariant();
    }

    // The private init accessors are for EF Core, which maps only properties it can set.
    public decimal Amount { get; private init; }

    public string Currency
    {
        get => _currency ?? DefaultCurrency;
        private init => _currency = value;
    }

    public bool IsZero => Amount == 0m;
    public bool IsPositive => Amount > 0m;
    public bool IsNegative => Amount < 0m;

    public static Money Zero(string currency = DefaultCurrency) => new(0m, currency);
    public static Money Eur(decimal amount) => new(amount);
    public static Money Max(Money left, Money right) => left >= right ? left : right;

    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount + right.Amount, left.Currency);
    }

    public static Money operator -(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount - right.Amount, left.Currency);
    }

    public static Money operator -(Money value) => new(-value.Amount, value.Currency);
    public static Money operator *(Money value, decimal factor) => new(value.Amount * factor, value.Currency);

    public static bool operator >(Money left, Money right) => Compare(left, right) > 0;
    public static bool operator <(Money left, Money right) => Compare(left, right) < 0;
    public static bool operator >=(Money left, Money right) => Compare(left, right) >= 0;
    public static bool operator <=(Money left, Money right) => Compare(left, right) <= 0;

    // Custom equality so default(Money) equals Money.Zero() ("EUR" vs the null backing field).
    public bool Equals(Money other) => Amount == other.Amount && Currency == other.Currency;
    public override int GetHashCode() => HashCode.Combine(Amount, Currency);

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Amount:N2} {Currency}");

    private static int Compare(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return left.Amount.CompareTo(right.Amount);
    }

    private static void EnsureSameCurrency(Money left, Money right)
    {
        if (left.Currency != right.Currency)
        {
            throw new DomainException("money.currency_mismatch", $"Cannot combine {left.Currency} with {right.Currency}.");
        }
    }
}

public static class MoneyExtensions
{
    /// <summary>Adds up amounts. An empty sequence returns zero in <paramref name="currency"/>.</summary>
    public static Money Sum(this IEnumerable<Money> values, string currency = Money.DefaultCurrency) =>
        values.Aggregate((Money?)null, (total, next) => total is null ? next : total.Value + next)
        ?? Money.Zero(currency);

    public static Money Sum<T>(this IEnumerable<T> source, Func<T, Money> selector) =>
        source.Select(selector).Sum();
}
