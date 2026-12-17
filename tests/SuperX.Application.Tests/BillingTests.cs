using SuperX.Application.Abstractions;
using SuperX.Application.Billing;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Application.Ordering;
using SuperX.Domain.Billing;
using SuperX.Domain.Common;

namespace SuperX.Application.Tests;

/// <summary>Bank transfers, overdue reminders, credit notes and their PDFs.</summary>
public sealed class BillingTests : ShopTests
{
    private BillingService Billing => Shop.Get<BillingService>();

    [Fact]
    public async Task Bank_transfers_pay_an_invoice_in_parts()
    {
        var (company, invoiceId) = await CompanyInvoiceAsync(); // 120.00 due

        var partly = await Billing.RegisterBankPaymentAsync(invoiceId, 20m, "BANK-1");
        var paid = await Billing.RegisterBankPaymentAsync(invoiceId, 100m, "BANK-2");

        Assert.Equal((InvoiceStatus.PartiallyPaid, 100m), (partly.Status, partly.AmountDue));
        Assert.Equal((InvoiceStatus.Paid, 0m), (paid.Status, paid.AmountDue));
        Assert.Single(Shop.Mailbox.To(await Shop.EmailOfAsync(company)), m => m.Subject.StartsWith("Payment received", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Paying_more_than_is_due_is_refused()
    {
        var (_, invoiceId) = await CompanyInvoiceAsync();

        var error = await Assert.ThrowsAsync<DomainException>(() => Billing.RegisterBankPaymentAsync(invoiceId, 500m, "BANK-1"));

        Assert.Equal("invoice.overpayment", error.Code);
    }

    [Fact]
    public async Task Overdue_reminders_go_out_only_after_the_due_date()
    {
        var (company, invoiceId) = await CompanyInvoiceAsync(paymentTermDays: 15);

        Assert.Equal(0, await Billing.SendOverdueRemindersAsync());
        Assert.Empty((await Billing.ListInvoicesAsync(overdueOnly: true)).Items);

        Shop.Clock.Advance(TimeSpan.FromDays(16));

        Assert.Equal(1, await Billing.SendOverdueRemindersAsync());
        var invoice = Assert.Single((await Billing.ListInvoicesAsync(overdueOnly: true)).Items);
        Assert.Equal(invoiceId, invoice.Id);
        Assert.True(invoice.IsOverdue);
        Assert.Single(Shop.Mailbox.To(await Shop.EmailOfAsync(company)), m => m.Subject == $"Reminder: invoice {invoice.Number} is overdue");
    }

    [Fact]
    public async Task Invoices_can_be_filtered_by_client_and_status()
    {
        var (company, invoiceId) = await CompanyInvoiceAsync();
        await CompanyInvoiceAsync();
        await Billing.RegisterBankPaymentAsync(invoiceId, 120m, "BANK-1");

        Assert.Single((await Billing.ListInvoicesAsync(clientId: company)).Items);
        Assert.Single((await Billing.ListInvoicesAsync(status: InvoiceStatus.Paid)).Items);
        Assert.Equal(2, (await Billing.ListInvoicesAsync()).TotalCount);
    }

    [Fact]
    public async Task A_credit_note_can_put_returned_goods_back_in_stock_and_is_emailed_as_a_pdf()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync(stock: 5);
        var order = await Shop.OrderAsync(client, article, quantity: 2);
        var orders = Shop.Get<OrderService>();
        var invoiceId = (await orders.ConfirmAsync(order.Id)).InvoiceId;
        await orders.ShipAsync(order.Id);
        var line = (await Billing.GetInvoiceAsync(invoiceId)).Lines[0];

        var creditNote = await Billing.IssueCreditNoteAsync(
            invoiceId, new IssueCreditNoteRequest([new CreditNoteLineRequest(line.Id, 1)], "Damaged", ReturnToStock: true));

        Assert.Equal(120m, creditNote.Total);
        Assert.Equal(4, (await Shop.StockOfAsync(article)).Available);
        Assert.Equal(InvoiceStatus.Paid, (await Billing.GetInvoiceAsync(invoiceId)).Status); // half credited, half paid
        Assert.Single(await Billing.ListCreditNotesAsync(invoiceId: invoiceId));
        var mail = Assert.Single(Shop.Mailbox.To(await Shop.EmailOfAsync(client)), m => m.Subject == $"Credit note {creditNote.Number}");
        Assert.Equal($"{creditNote.Number}.pdf", Assert.Single(mail.Attachments).FileName);
    }

    [Fact]
    public async Task Pdfs_are_found_only_for_their_own_client()
    {
        var (company, invoiceId) = await CompanyInvoiceAsync();
        var documents = Shop.Get<BillingDocuments>();

        var pdf = await documents.InvoicePdfAsync(invoiceId, company);

        Assert.Equal(BillingDocuments.PdfContentType, pdf.ContentType);
        Assert.Equal("%PDF"u8.ToArray(), pdf.Content[..4]);
        await Assert.ThrowsAsync<NotFoundException>(() => documents.InvoicePdfAsync(invoiceId, Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => documents.CreditNotePdfAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task A_failing_email_does_not_undo_the_change()
    {
        await using var shop = new TestShop();
        var client = await shop.CardClientAsync();
        var order = await shop.OrderAsync(client, await shop.ArticleAsync());
        shop.Mailbox.FailWith = new InvalidOperationException("Mail server down");

        var result = await shop.Get<OrderService>().ConfirmAsync(order.Id);

        Assert.Equal(InvoiceStatus.Paid, result.InvoiceStatus);
        Assert.DoesNotContain(shop.Mailbox.To(await shop.EmailOfAsync(client)), m => m.Subject.StartsWith("Invoice", StringComparison.Ordinal));
    }

    private async Task<(Guid Company, Guid InvoiceId)> CompanyInvoiceAsync(int paymentTermDays = 30)
    {
        var company = await Shop.CompanyAsync(paymentTermDays: paymentTermDays);
        var order = await Shop.OrderAsync(company, await Shop.ArticleAsync());
        return (company, (await Shop.Get<OrderService>().ConfirmAsync(order.Id)).InvoiceId);
    }
}
