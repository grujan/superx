using SuperX.Domain.Billing;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;

namespace SuperX.Domain.Tests.Billing;

public class InvoiceTests
{
    // 2 x 100 + 20% VAT = 240
    private static Invoice CompanyInvoice() => TestData.InvoiceFor(TestData.Company(), (TestData.Article(100m), 2));

    private static Invoice PaidCardInvoice()
    {
        var invoice = TestData.InvoiceFor(TestData.Individual(), (TestData.Article(100m), 2));
        invoice.RegisterPayment(invoice.AmountDue, PaymentMethod.Card, "ch_1", TestData.Now);
        return invoice;
    }

    [Fact]
    public void Only_confirmed_orders_can_be_invoiced()
    {
        var client = TestData.Individual();
        var order = TestData.PlacedOrder(client, (TestData.Article(), 1));

        var ex = Assert.Throws<DomainException>(() => Invoice.Issue("INV-1", order, client, TestData.Now));
        Assert.Equal("invoice.order_not_confirmed", ex.Code);
    }

    [Fact]
    public void Due_date_follows_the_clients_payment_terms()
    {
        var invoice = TestData.InvoiceFor(TestData.Company(paymentTermDays: 15), (TestData.Article(), 1));

        Assert.Equal(new DateOnly(2026, 12, 16), invoice.DueDate);
    }

    [Fact]
    public void Paying_in_full_marks_the_invoice_paid_and_raises_an_event()
    {
        var invoice = CompanyInvoice();

        invoice.RegisterPayment(Money.Eur(240m), PaymentMethod.BankTransfer, "TRX-1", TestData.Now);

        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Contains(invoice.DomainEvents, e => e is InvoicePaidEvent);
    }

    [Fact]
    public void Partial_payment_leaves_the_rest_due()
    {
        var invoice = CompanyInvoice();

        invoice.RegisterPayment(Money.Eur(100m), PaymentMethod.BankTransfer, "TRX-1", TestData.Now);

        Assert.Equal(InvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(Money.Eur(140m), invoice.AmountDue);
    }

    [Fact]
    public void Paying_more_than_is_due_is_rejected()
    {
        var invoice = CompanyInvoice();

        var ex = Assert.Throws<DomainException>(() =>
            invoice.RegisterPayment(Money.Eur(240.01m), PaymentMethod.BankTransfer, "TRX-1", TestData.Now));
        Assert.Equal("invoice.overpayment", ex.Code);
    }

    [Fact]
    public void Crediting_part_of_an_unpaid_invoice_lowers_the_amount_due()
    {
        var invoice = CompanyInvoice();

        var note = invoice.IssueCreditNote("CN-1", [new CreditLineRequest(invoice.Lines[0].Id, 1)], "Returned", TestData.Now);

        Assert.Equal(Money.Eur(120m), note.Totals.Gross);
        Assert.Equal(Money.Eur(120m), invoice.AmountDue);
        Assert.Equal(InvoiceStatus.Issued, invoice.Status);
    }

    [Fact]
    public void Crediting_more_than_was_invoiced_is_rejected_and_changes_nothing()
    {
        var invoice = CompanyInvoice();
        var line = invoice.Lines[0];

        Assert.Throws<DomainException>(() =>
            invoice.IssueCreditNote("CN-1", [new CreditLineRequest(line.Id, 3)], "Returned", TestData.Now));

        Assert.Equal(0, line.CreditedQuantity);
        Assert.Equal(Money.Zero(), invoice.CreditedAmount);
    }

    [Fact]
    public void The_same_line_cannot_be_credited_twice_beyond_its_quantity()
    {
        var invoice = CompanyInvoice();
        var lineId = invoice.Lines[0].Id;
        invoice.IssueCreditNote("CN-1", [new CreditLineRequest(lineId, 2)], "Returned", TestData.Now);

        Assert.Throws<DomainException>(() =>
            invoice.IssueCreditNote("CN-2", [new CreditLineRequest(lineId, 1)], "Returned again", TestData.Now));
    }

    [Fact]
    public void Crediting_a_paid_invoice_creates_a_refund_that_settles_it()
    {
        var invoice = PaidCardInvoice();

        invoice.IssueCreditNote("CN-1", [new CreditLineRequest(invoice.Lines[0].Id, 1)], "Returned", TestData.Now);
        Assert.Equal(Money.Eur(120m), invoice.RefundDue);

        invoice.RegisterRefund(Money.Eur(120m), "re_1", TestData.Now);
        Assert.Equal(Money.Zero(), invoice.Balance);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public void Refunds_cannot_exceed_what_is_owed()
    {
        var invoice = PaidCardInvoice();

        Assert.Throws<DomainException>(() => invoice.RegisterRefund(Money.Eur(1m), "re_1", TestData.Now));
    }

    [Fact]
    public void Crediting_everything_marks_the_invoice_credited()
    {
        var invoice = CompanyInvoice();

        invoice.CreditRemaining("CN-1", "Order cancelled", TestData.Now);

        Assert.Equal(InvoiceStatus.Credited, invoice.Status);
        Assert.Equal(Money.Zero(), invoice.AmountDue);
        Assert.Throws<DomainException>(() => invoice.CreditRemaining("CN-2", "Again", TestData.Now));
    }

    [Fact]
    public void Unpaid_invoices_become_overdue_after_the_due_date()
    {
        var invoice = CompanyInvoice(); // due 2026-12-16

        Assert.False(invoice.IsOverdue(new DateTimeOffset(2026, 12, 16, 23, 0, 0, TimeSpan.Zero)));
        Assert.True(invoice.IsOverdue(new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero)));
    }
}
