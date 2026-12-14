using SuperX.Domain.Billing;
using SuperX.Domain.Catalog;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Ordering;

namespace SuperX.Domain.Tests;

/// <summary>Builders that keep the tests focused on the one thing they check.</summary>
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    public static Address Address() => new("Main street 1", "Belgrade", "11000", "Serbia");

    public static Article Article(decimal price = 100m, string sku = "ART-001", VatRate? vat = null) =>
        new(sku, $"Article {sku}", Money.Eur(price), vat ?? VatRate.Standard, Guid.NewGuid());

    public static Client Individual() =>
        Client.Individual("Ana", new EmailAddress("ana@example.com"), Address());

    public static Client Company(decimal creditLimit = 1_000m, int paymentTermDays = 15) =>
        Client.Company("Acme", new EmailAddress("billing@acme.example"), Address(), "RS123", paymentTermDays, Money.Eur(creditLimit));

    public static Order PlacedOrder(Client client, params (Article Article, int Quantity)[] items) =>
        Order.Place("SO-2026-00001", client, [.. items.Select(i => new OrderItem(i.Article, i.Quantity))], Now);

    public static Invoice InvoiceFor(Client client, params (Article Article, int Quantity)[] items)
    {
        var order = PlacedOrder(client, items);
        order.Confirm(Now);
        return Invoice.Issue("INV-2026-00001", order, client, Now);
    }
}
