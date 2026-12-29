using System.Net;
using System.Net.Http.Json;
using SuperX.Application.Contracts;
using SuperX.Domain.Billing;
using SuperX.Domain.Ordering;
using SuperX.Domain.Users;
using SuperX.Infrastructure.Seeding;

namespace SuperX.Api.Tests;

/// <summary>
/// Each back-office screen's endpoints over HTTP: routes, status codes and permissions. The rules
/// behind them are tested in SuperX.Application.Tests; these check the wiring.
/// </summary>
[Collection(nameof(ShopApiCollection))]
public class BackOfficeTests(ShopApiFactory factory) : ApiTestBase(factory)
{
    private static readonly AddressDto Address = new("Street 1", "Belgrade", "11000", "Serbia");

    [Fact]
    public async Task Sales_register_and_block_clients()
    {
        var sales = await SignInAsync(SalesEmail);

        var created = await sales.PostAsJsonAsync(
            "/api/clients/individuals", new RegisterIndividualRequest("Iva", $"iva-{Guid.NewGuid():N}@example.com", Address), Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var client = (await created.Content.ReadFromJsonAsync<ClientDto>(Json))!;
        Assert.Equal(created.Headers.Location!.AbsolutePath, $"/api/clients/{client.Id}");

        Assert.Equal(HttpStatusCode.NoContent, (await sales.PostAsJsonAsync($"/api/clients/{client.Id}/block", new BlockClientRequest("Fraud check"), Json)).StatusCode);
        Assert.True((await sales.GetFromJsonAsync<ClientDto>($"/api/clients/{client.Id}", Json))!.IsBlocked);

        Assert.Equal(HttpStatusCode.NoContent, (await sales.PostAsync($"/api/clients/{client.Id}/unblock", null)).StatusCode);
        var all = await sales.GetFromJsonAsync<List<ClientDto>>("/api/clients", Json);
        Assert.False(all!.Single(c => c.Id == client.Id).IsBlocked);
    }

    [Fact]
    public async Task Admins_manage_the_catalog_and_hidden_articles_leave_the_shop()
    {
        var admin = await AdminAsync();
        var category = await admin.PostAsJsonAsync("/api/categories", new CreateCategoryRequest($"Test {Guid.NewGuid():N}"), Json);
        Assert.Equal(HttpStatusCode.Created, category.StatusCode);
        var categoryId = (await category.Content.ReadFromJsonAsync<CategoryDto>(Json))!.Id;

        var sku = $"T-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var created = await admin.PostAsJsonAsync("/api/articles", new CreateArticleRequest(sku, "Test lamp", 25m, 0.20m, categoryId), Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var article = (await created.Content.ReadFromJsonAsync<ArticleDto>(Json))!;

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/articles/{article.Id}/price", new ChangePriceRequest(30m), Json)).StatusCode);
        Assert.Equal(30m, (await Http.GetFromJsonAsync<ArticleDto>($"/api/articles/{article.Id}", Json))!.Price);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/articles/{article.Id}/deactivate", null)).StatusCode);
        Assert.Empty((await Http.GetFromJsonAsync<PagedResult<ArticleDto>>($"/api/articles?search={sku}", Json))!.Items);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/articles/{article.Id}/activate", null)).StatusCode);
        Assert.Single((await Http.GetFromJsonAsync<PagedResult<ArticleDto>>($"/api/articles?search={sku}", Json))!.Items);
    }

    [Fact]
    public async Task The_warehouse_restocks_and_reads_the_stock_report()
    {
        var warehouse = await SignInAsync(WarehouseEmail);
        var article = await ArticleAsync("WEBCAM-4K");

        var restocked = await warehouse.PostAsJsonAsync($"/api/stock/{article.Id}/restock", new RestockRequest(5, "PO-TEST"), Json);

        Assert.Equal(HttpStatusCode.OK, restocked.StatusCode);
        Assert.Equal(article.Available + 5, (await restocked.Content.ReadFromJsonAsync<StockDto>(Json))!.Available);
        var stock = await warehouse.GetFromJsonAsync<List<StockDto>>("/api/stock", Json);
        var report = await warehouse.GetFromJsonAsync<List<StockDto>>("/api/stock/report", Json);
        Assert.Equal(stock!.Count, report!.Count);
        Assert.All(await warehouse.GetFromJsonAsync<List<StockDto>>("/api/stock?lowOnly=true", Json) ?? [], s => Assert.True(s.IsLow));
    }

    [Fact]
    public async Task Orders_are_shipped_or_cancelled()
    {
        var customer = await NewCustomerAsync();
        var sales = await SignInAsync(SalesEmail);
        var warehouse = await SignInAsync(WarehouseEmail);
        var shipped = await CheckoutAsync(customer, "BOOK-CSHARP", 1);
        var cancelled = await CheckoutAsync(customer, "BOOK-CSHARP", 1);

        (await sales.PostAsync($"/api/orders/{shipped.Id}/confirm", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await warehouse.PostAsync($"/api/orders/{shipped.Id}/ship", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await sales.PostAsJsonAsync($"/api/orders/{cancelled.Id}/cancel", new CancelOrderRequest("Duplicate"), Json)).StatusCode);

        var orders = await warehouse.GetFromJsonAsync<PagedResult<OrderDto>>($"/api/orders?clientId={customer.ClientId}", Json);
        Assert.Equal([OrderStatus.Cancelled, OrderStatus.Shipped], orders!.Items.Select(o => o.Status));
        Assert.Equal("Duplicate", (await sales.GetFromJsonAsync<OrderDto>($"/api/orders/{cancelled.Id}", Json))!.CancellationReason);
    }

    [Fact]
    public async Task Billing_records_bank_transfers_and_sends_reminders()
    {
        var company = await NewCompanyCustomerAsync(creditLimit: 1000m);
        var sales = await SignInAsync(SalesEmail);
        var order = await CheckoutAsync(company, "BOOK-CSHARP", 1);
        (await sales.PostAsync($"/api/orders/{order.Id}/confirm", null)).EnsureSuccessStatusCode();
        var invoice = Assert.Single((await sales.GetFromJsonAsync<PagedResult<InvoiceDto>>($"/api/invoices?clientId={company.ClientId}", Json))!.Items);

        var paid = await sales.PostAsJsonAsync($"/api/invoices/{invoice.Id}/payments", new RegisterPaymentRequest(invoice.AmountDue, "BANK-TEST"), Json);

        Assert.Equal(InvoiceStatus.Paid, (await paid.Content.ReadFromJsonAsync<InvoiceDto>(Json))!.Status);
        var reminders = await sales.PostAsync("/api/invoices/overdue-reminders", null);
        Assert.Equal(HttpStatusCode.OK, reminders.StatusCode);
        Assert.NotNull(await reminders.Content.ReadFromJsonAsync<OverdueRemindersResult>(Json));
        Assert.Empty((await sales.GetFromJsonAsync<List<CreditNoteDto>>($"/api/credit-notes?invoiceId={invoice.Id}", Json))!);
    }

    [Fact]
    public async Task The_cart_changes_quantities_and_removes_items()
    {
        var customer = await NewCustomerAsync();
        var book = await ArticleAsync("BOOK-CSHARP");
        (await AddToCartAsync(customer, book.Id, 1)).EnsureSuccessStatusCode();

        var changed = await customer.Http.PutAsJsonAsync($"/api/me/cart/items/{book.Id}", new ChangeCartQuantityRequest(3), Json);
        Assert.Equal(3, Assert.Single((await changed.Content.ReadFromJsonAsync<CartDto>(Json))!.Lines).Quantity);

        var removed = await customer.Http.DeleteAsync($"/api/me/cart/items/{book.Id}");
        Assert.Empty((await removed.Content.ReadFromJsonAsync<CartDto>(Json))!.Lines);
        Assert.Empty((await customer.Http.GetFromJsonAsync<CartDto>("/api/me/cart", Json))!.Lines);
    }

    [Fact]
    public async Task Admins_reactivate_users()
    {
        var admin = await AdminAsync();
        var email = $"staff-{Guid.NewGuid():N}@example.com";
        var created = await admin.PostAsJsonAsync("/api/users", new CreateUserRequest("Temp", email, DemoData.DemoPassword, UserRole.Warehouse), Json);
        var user = (await created.Content.ReadFromJsonAsync<UserDto>(Json))!;

        (await admin.PostAsync($"/api/users/{user.Id}/deactivate", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInResponseAsync(email, DemoData.DemoPassword)).StatusCode);

        var activated = await admin.PostAsync($"/api/users/{user.Id}/activate", null);
        Assert.True((await activated.Content.ReadFromJsonAsync<UserDto>(Json))!.IsActive);
        Assert.Equal(HttpStatusCode.OK, (await SignInResponseAsync(email, DemoData.DemoPassword)).StatusCode);
        Assert.Contains((await admin.GetFromJsonAsync<List<UserDto>>("/api/users", Json))!, u => u.Id == user.Id);
    }

    [Fact]
    public async Task The_OpenAPI_document_describes_bearer_sign_in()
    {
        var document = await Http.GetStringAsync("/openapi/v1.json");

        Assert.Contains("\"bearer\"", document, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/api/invoices/{id}/pdf", document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Swagger_UI_opens_without_signing_in()
    {
        var page = await Http.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("swagger-ui", await page.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
