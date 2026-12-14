using SuperX.Domain.Clients;
using SuperX.Domain.Common;

namespace SuperX.Domain.Tests.Clients;

public class ClientTests
{
    [Fact]
    public void Companies_cannot_go_over_their_credit_limit()
    {
        var company = TestData.Company(creditLimit: 1_000m);

        Assert.Throws<CreditLimitExceededException>(() =>
            company.EnsureCreditAvailable(outstanding: Money.Eur(800m), newAmount: Money.Eur(201m)));
    }

    [Fact]
    public void Companies_can_use_their_credit_limit_exactly()
    {
        var company = TestData.Company(creditLimit: 1_000m);

        company.EnsureCreditAvailable(outstanding: Money.Eur(800m), newAmount: Money.Eur(200m));
    }

    [Fact]
    public void Card_clients_have_no_credit_check()
    {
        var individual = TestData.Individual();

        individual.EnsureCreditAvailable(Money.Eur(1_000_000m), Money.Eur(1_000_000m));
        Assert.Equal(PaymentMethod.Card, individual.PaymentMethod);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Client.MaxPaymentTermDays + 1)]
    public void Payment_terms_must_be_reasonable(int days) =>
        Assert.Throws<DomainException>(() => TestData.Company(paymentTermDays: days));
}
