using System.Net;
using System.Net.Http.Json;
using SuperX.Application.Contracts;
using SuperX.Domain.Billing;
using SuperX.Domain.Ordering;

namespace SuperX.Api.Tests;

[Collection(nameof(ShopApiCollection))]
public class ShopApiTests(ShopApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Catalog_search_is_paged()
    {
        var page = await Http.GetFromJsonAsync<PagedResult<ArticleDto>>("/api/articles?pageSize=5&page=2", Json);

        Assert.NotNull(page);
        Assert.Equal(2, page.Page);
        Assert.Equal(5, page.Items.Count);
        Assert.True(page.TotalCount > 10);
    }

    [Fact]
    public async Task Card_client_can_buy_and_is_charged_on_confirmation()
    {
        var customer = await NewCustomerAsync();
        var sales = await SignInAsync(SalesEmail);

        var order = await CheckoutAsync(customer, "BOOK-CSHARP", 2);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(88m, order.Total); // 2 x 40 + 10% VAT

        var confirmed = await sales.PostAsync($"/api/orders/{order.Id}/confirm", null);
        var result = await confirmed.Content.ReadFromJsonAsync<ConfirmOrderResult>(Json);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal(InvoiceStatus.Paid, result!.InvoiceStatus);
        Assert.Equal(0m, result.AmountDue);
        var invoices = await customer.Http.GetFromJsonAsync<PagedResult<InvoiceDto>>("/api/me/invoices", Json);
        Assert.Equal(result.InvoiceId, Assert.Single(invoices!.Items).Id);
    }

    [Fact]
    public async Task Returning_goods_issues_a_credit_note_and_restocks()
    {
        var admin = await AdminAsync();
        var customer = await NewCustomerAsync();
        var book = await ArticleAsync("BOOK-CLEAN");
        var order = await CheckoutAsync(customer, "BOOK-CLEAN", 1);
        var confirm = await (await admin.PostAsync($"/api/orders/{order.Id}/confirm", null)).Content.ReadFromJsonAsync<ConfirmOrderResult>(Json);
        (await admin.PostAsync($"/api/orders/{order.Id}/ship", null)).EnsureSuccessStatusCode();
        var invoice = await admin.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{confirm!.InvoiceId}", Json);

        var response = await admin.PostAsJsonAsync(
            $"/api/invoices/{invoice!.Id}/credit-notes",
            new IssueCreditNoteRequest([new CreditNoteLineRequest(invoice.Lines[0].Id, 1)], "Damaged", ReturnToStock: true),
            Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var refreshed = await admin.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{invoice.Id}", Json);
        Assert.Equal(InvoiceStatus.Credited, refreshed!.Status);
        Assert.Contains(refreshed.Payments, p => p.IsRefund);
        Assert.Equal(book.Available, (await ArticleAsync("BOOK-CLEAN")).Available);
        Assert.Single((await customer.Http.GetFromJsonAsync<List<CreditNoteDto>>("/api/me/credit-notes", Json))!);
    }

    [Fact]
    public async Task Invalid_input_returns_400_with_the_failing_fields()
    {
        var admin = await AdminAsync();

        var response = await admin.PostAsJsonAsync("/api/articles", new { sku = "x", name = "", price = 0, vatRate = 2, categoryId = Guid.Empty }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal("validation_failed", problem.GetProperty("code").GetString());
        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Sku", out _));
        Assert.True(errors.TryGetProperty("Price", out _));
        Assert.True(errors.TryGetProperty("CategoryId", out _));
    }

    [Fact]
    public async Task Unknown_ids_return_404_problem_details()
    {
        var admin = await AdminAsync();

        var response = await admin.GetAsync($"/api/orders/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", await CodeAsync(response));
    }

    [Fact]
    public async Task Ordering_more_than_is_in_stock_returns_422_with_a_code()
    {
        var customer = await NewCustomerAsync();
        var monitor = await ArticleAsync("MON-34-UW");
        (await AddToCartAsync(customer, monitor.Id, monitor.Available + 1)).EnsureSuccessStatusCode();

        var response = await customer.Http.PostAsync("/api/me/cart/checkout", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("stock.insufficient", await CodeAsync(response));
    }

    [Fact]
    public async Task Confirming_an_order_twice_returns_409()
    {
        var admin = await AdminAsync();
        var order = await CheckoutAsync(await NewCustomerAsync(), "USB-HUB", 1);
        (await admin.PostAsync($"/api/orders/{order.Id}/confirm", null)).EnsureSuccessStatusCode();

        var response = await admin.PostAsync($"/api/orders/{order.Id}/confirm", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("order.invalid_status", await CodeAsync(response));
    }

    [Fact]
    public async Task Company_over_its_credit_limit_cannot_be_confirmed()
    {
        var admin = await AdminAsync();
        var company = await NewCompanyCustomerAsync(creditLimit: 100m);
        var order = await CheckoutAsync(company, "KEYB-01", 2); // 144.00 incl. VAT

        var response = await admin.PostAsync($"/api/orders/{order.Id}/confirm", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("client.credit_limit_exceeded", await CodeAsync(response));
    }
}
