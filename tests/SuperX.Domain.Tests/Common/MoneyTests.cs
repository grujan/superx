using SuperX.Domain.Common;

namespace SuperX.Domain.Tests.Common;

public class MoneyTests
{
    [Theory]
    [InlineData(1.005, 1.01)]
    [InlineData(1.004, 1.00)]
    [InlineData(-1.005, -1.01)]
    public void Rounds_to_two_decimals_away_from_zero(decimal input, decimal expected) =>
        Assert.Equal(expected, Money.Eur(input).Amount);

    [Fact]
    public void Adding_different_currencies_is_rejected()
    {
        var ex = Assert.Throws<DomainException>(() => Money.Eur(1m) + new Money(1m, "USD"));
        Assert.Equal("money.currency_mismatch", ex.Code);
    }

    [Fact]
    public void Default_money_equals_zero_euro() => Assert.Equal(Money.Zero(), default);

    [Fact]
    public void Sum_of_nothing_is_zero() => Assert.Equal(Money.Zero(), Array.Empty<Money>().Sum());

    [Fact]
    public void Vat_is_calculated_on_the_net_amount() =>
        Assert.Equal(Money.Eur(4.60m), VatRate.Standard.Of(Money.Eur(23m)));

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1)]
    public void Vat_rate_must_be_a_fraction(decimal rate) =>
        Assert.Throws<DomainException>(() => new VatRate(rate));

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("Ana <ana@example.com>")]
    [InlineData("")]
    public void Invalid_email_addresses_are_rejected(string email) =>
        Assert.Throws<DomainException>(() => new EmailAddress(email));
}
