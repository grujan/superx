using System.Net;
using System.Net.Http.Json;
using SuperX.Application.Contracts;

namespace SuperX.Api.Tests;

/// <summary>Invoice and credit note PDFs: emailed to the client, and downloadable by the right people.</summary>
[Collection(nameof(ShopApiCollection))]
public class BillingDocumentTests(ShopApiFactory factory) : ApiTestBase(factory)
{
    private readonly Mailbox _mailbox = factory.Mailbox;

    [Fact]
    public async Task Confirming_an_order_emails_the_invoice_pdf_to_the_client()
    {
        var company = await NewCompanyCustomerAsync(creditLimit: 1000m);
        var order = await CheckoutAsync(company, "BOOK-CSHARP", 1);

        var invoice = await ConfirmAsync(order.Id);

        var email = await _mailbox.SingleAsync(company.Email, $"Invoice {invoice.Number}");
        Assert.Contains($"quoting {invoice.Number}", email.Text);
        var attachment = Assert.Single(email.Attachments);
        Assert.Equal($"{invoice.Number}.pdf", attachment.FileName);
        Assert.Equal("application/pdf", attachment.ContentType);
    }

    [Fact]
    public async Task Customers_download_their_own_invoices_and_credit_notes_only()
    {
        var customer = await NewCustomerAsync();
        var stranger = await NewCustomerAsync();
        var invoice = await ConfirmAsync((await CheckoutAsync(customer, "BOOK-CLEAN", 1)).Id);
        var creditNote = await CreditAsync(invoice);

        await AssertPdfAsync(await customer.Http.GetAsync($"/api/me/invoices/{invoice.Id}/pdf"), invoice.Number);
        await AssertPdfAsync(await customer.Http.GetAsync($"/api/me/credit-notes/{creditNote.Id}/pdf"), creditNote.Number);

        // Someone else's documents don't exist, as far as a customer can tell.
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.GetAsync($"/api/me/invoices/{invoice.Id}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Http.GetAsync($"/api/me/credit-notes/{creditNote.Id}/pdf")).StatusCode);

        var email = await _mailbox.SingleAsync(customer.Email, $"Credit note {creditNote.Number}");
        Assert.Equal($"{creditNote.Number}.pdf", Assert.Single(email.Attachments).FileName);
    }

    [Fact]
    public async Task Billing_staff_download_any_invoice_pdf()
    {
        var customer = await NewCustomerAsync();
        var invoice = await ConfirmAsync((await CheckoutAsync(customer, "BOOK-CSHARP", 1)).Id);
        var creditNote = await CreditAsync(invoice);
        var sales = await SignInAsync(SalesEmail);
        var warehouse = await SignInAsync(WarehouseEmail);

        await AssertPdfAsync(await sales.GetAsync($"/api/invoices/{invoice.Id}/pdf"), invoice.Number);
        await AssertPdfAsync(await sales.GetAsync($"/api/credit-notes/{creditNote.Id}/pdf"), creditNote.Number);
        Assert.Equal(HttpStatusCode.Forbidden, (await warehouse.GetAsync($"/api/invoices/{invoice.Id}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Http.GetAsync($"/api/invoices/{invoice.Id}/pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sales.GetAsync($"/api/invoices/{Guid.NewGuid()}/pdf")).StatusCode);
    }

    private async Task<InvoiceDto> ConfirmAsync(Guid orderId)
    {
        var sales = await SignInAsync(SalesEmail);
        var confirmed = await sales.PostAsync($"/api/orders/{orderId}/confirm", null);
        confirmed.EnsureSuccessStatusCode();
        var result = await confirmed.Content.ReadFromJsonAsync<ConfirmOrderResult>(Json);
        return (await sales.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{result!.InvoiceId}", Json))!;
    }

    private async Task<CreditNoteDto> CreditAsync(InvoiceDto invoice)
    {
        var sales = await SignInAsync(SalesEmail);
        var response = await sales.PostAsJsonAsync(
            $"/api/invoices/{invoice.Id}/credit-notes",
            new IssueCreditNoteRequest([new CreditNoteLineRequest(invoice.Lines[0].Id, 1)], "Damaged", ReturnToStock: false),
            Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreditNoteDto>(Json))!;
    }

    private static async Task AssertPdfAsync(HttpResponseMessage response, string number)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"{number}.pdf", response.Content.Headers.ContentDisposition?.FileNameStar);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF"u8.ToArray(), bytes[..4]);
    }
}
