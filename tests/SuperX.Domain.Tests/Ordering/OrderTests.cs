using SuperX.Domain.Common;
using SuperX.Domain.Ordering;

namespace SuperX.Domain.Tests.Ordering;

public class OrderTests
{
    [Fact]
    public void Totals_add_up_net_and_vat_per_line()
    {
        var laptop = TestData.Article(100m, "LAPTOP");
        var book = TestData.Article(50m, "BOOK", VatRate.Reduced);

        var order = TestData.PlacedOrder(TestData.Individual(), (laptop, 2), (book, 1));

        Assert.Equal(Money.Eur(250m), order.Totals.Net);
        Assert.Equal(Money.Eur(45m), order.Totals.Vat); // 40 + 5
        Assert.Equal(Money.Eur(295m), order.Totals.Gross);
    }

    [Fact]
    public void Lines_keep_the_price_at_the_time_of_ordering()
    {
        var article = TestData.Article(100m);
        var order = TestData.PlacedOrder(TestData.Individual(), (article, 1));

        article.ChangePrice(Money.Eur(150m));

        Assert.Equal(Money.Eur(100m), order.Lines[0].UnitPrice);
    }

    [Fact]
    public void Same_article_twice_becomes_one_line()
    {
        var article = TestData.Article();

        var order = TestData.PlacedOrder(TestData.Individual(), (article, 1), (article, 2));

        Assert.Equal(3, Assert.Single(order.Lines).Quantity);
    }

    [Fact]
    public void Placing_an_order_raises_an_event()
    {
        var order = TestData.PlacedOrder(TestData.Individual(), (TestData.Article(), 1));

        var placed = Assert.IsType<OrderPlacedEvent>(Assert.Single(order.DomainEvents));
        Assert.Equal(order.Number, placed.Number);
    }

    [Fact]
    public void Blocked_clients_cannot_order()
    {
        var client = TestData.Individual();
        client.Block("Unpaid invoices");

        var ex = Assert.Throws<DomainException>(() => TestData.PlacedOrder(client, (TestData.Article(), 1)));
        Assert.Equal("client.blocked", ex.Code);
    }

    [Fact]
    public void An_order_cannot_be_confirmed_twice()
    {
        var order = TestData.PlacedOrder(TestData.Individual(), (TestData.Article(), 1));
        order.Confirm(TestData.Now);

        Assert.Throws<InvalidStatusTransitionException>(() => order.Confirm(TestData.Now));
    }

    [Fact]
    public void Only_confirmed_orders_can_ship()
    {
        var order = TestData.PlacedOrder(TestData.Individual(), (TestData.Article(), 1));

        Assert.Throws<InvalidStatusTransitionException>(() => order.Ship(TestData.Now));
    }

    [Fact]
    public void Shipped_orders_cannot_be_cancelled()
    {
        var order = TestData.PlacedOrder(TestData.Individual(), (TestData.Article(), 1));
        order.Confirm(TestData.Now);
        order.Ship(TestData.Now);

        Assert.Throws<InvalidStatusTransitionException>(() => order.Cancel("Too late", TestData.Now));
    }

    [Fact]
    public void Cancelling_a_confirmed_order_says_so_in_the_event()
    {
        var order = TestData.PlacedOrder(TestData.Individual(), (TestData.Article(), 1));
        order.Confirm(TestData.Now);

        order.Cancel("Changed my mind", TestData.Now);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.True(order.DomainEvents.OfType<OrderCancelledEvent>().Single().WasConfirmed);
    }
}
