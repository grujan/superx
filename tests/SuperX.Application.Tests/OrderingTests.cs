using SuperX.Application.Billing;
using SuperX.Application.Carts;
using SuperX.Application.Clients;
using SuperX.Application.Ordering;
using SuperX.Domain.Billing;
using SuperX.Domain.Common;
using SuperX.Domain.Ordering;

namespace SuperX.Application.Tests;

/// <summary>From cart to shipped or cancelled order: stock, invoices, card payments and emails.</summary>
public sealed class OrderingTests : ShopTests
{
    [Fact]
    public async Task Checkout_reserves_the_stock_and_empties_the_cart()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync(stock: 10);

        var order = await Shop.OrderAsync(client, article, quantity: 3);

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(360m, order.Total); // 3 x 100 + 20% VAT
        Assert.Equal(7, (await Shop.StockOfAsync(article)).Available);
        Assert.Empty((await Shop.Get<CartService>().GetCartAsync(client)).Lines);
        Assert.Single(Shop.Mailbox.To(await Shop.EmailOfAsync(client)), m => m.Subject == $"We received your order {order.Number}");
    }

    [Fact]
    public async Task Checkout_reserves_nothing_when_one_line_is_out_of_stock()
    {
        var client = await Shop.CardClientAsync();
        var plenty = await Shop.ArticleAsync(stock: 10);
        var scarce = await Shop.ArticleAsync(stock: 1);
        var cart = Shop.Get<CartService>();
        await cart.AddItemAsync(client, plenty, 2);
        await cart.AddItemAsync(client, scarce, 2);

        var error = await Assert.ThrowsAsync<InsufficientStockException>(() => Shop.Get<CheckoutService>().PlaceOrderAsync(client));

        Assert.Equal("stock.insufficient", error.Code);
        Assert.Equal(10, (await Shop.StockOfAsync(plenty)).Available);
        Assert.Equal(2, (await cart.GetCartAsync(client)).Lines.Count);
    }

    [Fact]
    public async Task An_empty_cart_cannot_be_checked_out()
    {
        var client = await Shop.CardClientAsync();

        var error = await Assert.ThrowsAsync<DomainException>(() => Shop.Get<CheckoutService>().PlaceOrderAsync(client));

        Assert.Equal("order.empty", error.Code);
    }

    [Fact]
    public async Task A_blocked_client_cannot_order_until_unblocked()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync();
        var clients = Shop.Get<ClientService>();
        await clients.BlockAsync(client, "Unpaid invoices");

        var error = await Assert.ThrowsAsync<DomainException>(() => Shop.OrderAsync(client, article));
        Assert.Equal("client.blocked", error.Code);

        await clients.UnblockAsync(client);
        Assert.Equal(OrderStatus.Pending, (await Shop.Get<CheckoutService>().PlaceOrderAsync(client)).Status);
    }

    [Fact]
    public async Task Confirming_a_card_order_charges_the_card_and_emails_the_invoice()
    {
        var client = await Shop.CardClientAsync();
        var order = await Shop.OrderAsync(client, await Shop.ArticleAsync());

        var result = await Shop.Get<OrderService>().ConfirmAsync(order.Id);

        Assert.Equal(InvoiceStatus.Paid, result.InvoiceStatus);
        var mail = Shop.Mailbox.To(await Shop.EmailOfAsync(client));
        var invoiceMail = Assert.Single(mail, m => m.Subject == $"Invoice {result.InvoiceNumber}");
        Assert.Equal($"{result.InvoiceNumber}.pdf", Assert.Single(invoiceMail.Attachments).FileName);
        Assert.Single(mail, m => m.Subject == $"Payment received for {result.InvoiceNumber}");
    }

    [Fact]
    public async Task A_declined_card_leaves_the_invoice_open()
    {
        var client = await Shop.CardClientAsync();
        var order = await Shop.OrderAsync(client, await Shop.ArticleAsync());
        Shop.Cards.Decline = true;

        var result = await Shop.Get<OrderService>().ConfirmAsync(order.Id);

        Assert.Equal(InvoiceStatus.Issued, result.InvoiceStatus);
        Assert.Equal(120m, result.AmountDue);
        Assert.Equal(OrderStatus.Confirmed, (await Shop.Get<OrderService>().GetAsync(order.Id)).Status);
    }

    [Fact]
    public async Task Shipping_takes_the_reserved_stock_off_the_shelf()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync(stock: 10);
        var order = await Shop.OrderAsync(client, article, quantity: 4);
        var orders = Shop.Get<OrderService>();
        await orders.ConfirmAsync(order.Id);

        await orders.ShipAsync(order.Id);

        var stock = await Shop.StockOfAsync(article);
        Assert.Equal((6, 0, 6), (stock.OnHand, stock.Reserved, stock.Available));
        Assert.Equal(OrderStatus.Shipped, (await orders.GetAsync(order.Id)).Status);
        Assert.Contains(Shop.Mailbox.To(await Shop.EmailOfAsync(client)), m => m.Subject == $"Order {order.Number} has shipped");
    }

    [Fact]
    public async Task Cancelling_a_pending_order_releases_the_stock()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync(stock: 10);
        var order = await Shop.OrderAsync(client, article, quantity: 4);

        var creditNote = await Shop.Get<OrderService>().CancelAsync(order.Id, "Changed my mind");

        Assert.Null(creditNote);
        Assert.Equal(10, (await Shop.StockOfAsync(article)).Available);
        Assert.Contains(Shop.Mailbox.To(await Shop.EmailOfAsync(client)), m => m.Body.Contains("Changed my mind", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cancelling_a_confirmed_card_order_credits_the_invoice_and_refunds_the_card()
    {
        var client = await Shop.CardClientAsync();
        var order = await Shop.OrderAsync(client, await Shop.ArticleAsync());
        var confirmed = await Shop.Get<OrderService>().ConfirmAsync(order.Id);

        var creditNote = await Shop.Get<OrderService>().CancelAsync(order.Id, "Out of stock at the supplier");

        Assert.NotNull(creditNote);
        Assert.Equal(120m, creditNote.Total);
        var invoice = await Shop.Get<BillingService>().GetInvoiceAsync(confirmed.InvoiceId);
        Assert.Equal(InvoiceStatus.Credited, invoice.Status);
        Assert.Equal(0m, invoice.RefundDue);
        Assert.Contains(invoice.Payments, p => p.IsRefund);
    }

    [Fact]
    public async Task Cancelling_a_confirmed_company_order_leaves_the_refund_to_a_bank_transfer()
    {
        var company = await Shop.CompanyAsync();
        var order = await Shop.OrderAsync(company, await Shop.ArticleAsync());
        var confirmed = await Shop.Get<OrderService>().ConfirmAsync(order.Id);
        var billing = Shop.Get<BillingService>();
        await billing.RegisterBankPaymentAsync(confirmed.InvoiceId, 120m, "BANK-1");

        await Shop.Get<OrderService>().CancelAsync(order.Id, "Wrong model");

        var invoice = await billing.GetInvoiceAsync(confirmed.InvoiceId);
        Assert.Equal(120m, invoice.RefundDue);
        Assert.DoesNotContain(invoice.Payments, p => p.IsRefund);
    }

    [Fact]
    public async Task A_company_cannot_go_over_its_credit_limit()
    {
        var company = await Shop.CompanyAsync(creditLimit: 200m);
        var article = await Shop.ArticleAsync();
        var orders = Shop.Get<OrderService>();
        await orders.ConfirmAsync((await Shop.OrderAsync(company, article)).Id);
        var second = await Shop.OrderAsync(company, article);

        var error = await Assert.ThrowsAsync<CreditLimitExceededException>(() => orders.ConfirmAsync(second.Id));

        Assert.Equal("client.credit_limit_exceeded", error.Code);
        Assert.Equal(OrderStatus.Pending, (await orders.GetAsync(second.Id)).Status);
    }

    [Fact]
    public async Task Orders_are_listed_newest_first_and_filtered_by_client_and_status()
    {
        var ana = await Shop.CardClientAsync();
        var bob = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync();
        var first = await Shop.OrderAsync(ana, article);
        Shop.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await Shop.OrderAsync(ana, article);
        await Shop.OrderAsync(bob, article);
        var orders = Shop.Get<OrderService>();
        await orders.ConfirmAsync(first.Id);

        var anas = await orders.ListAsync(status: null, clientId: ana, page: 1, pageSize: 10);
        var pending = await orders.ListAsync(status: OrderStatus.Pending, clientId: ana, page: 1, pageSize: 10);

        Assert.Equal([second.Id, first.Id], anas.Items.Select(o => o.Id));
        Assert.Equal(second.Id, Assert.Single(pending.Items).Id);
    }
}
