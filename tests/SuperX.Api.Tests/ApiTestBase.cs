using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SuperX.Api.Security;
using SuperX.Application.Contracts;
using SuperX.Domain.Users;
using SuperX.Infrastructure.Seeding;

namespace SuperX.Api.Tests;

/// <summary>
/// Base for tests that call the API over HTTP, on the seeded demo data. Each test registers its
/// own customers, so tests sharing one server don't affect each other.
/// </summary>
public abstract class ApiTestBase(ShopApiFactory factory)
{
    protected const string AdminEmail = "admin@superx.example";
    protected const string SalesEmail = "sales@superx.example";
    protected const string WarehouseEmail = "warehouse@superx.example";

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>A caller that is not signed in.</summary>
    protected HttpClient Http { get; } = factory.CreateClient();

    /// <summary>A signed-in customer and the client they shop for.</summary>
    protected sealed record Customer(HttpClient Http, Guid UserId, Guid ClientId, string Email);

    protected async Task<HttpResponseMessage> SignInResponseAsync(string email, string password) =>
        await Http.PostAsJsonAsync("/api/auth/login", new SignInRequest(email, password), Json);

    /// <summary>A client that sends the token of the given demo account.</summary>
    protected async Task<HttpClient> SignInAsync(string email, string password = DemoData.DemoPassword)
    {
        var response = await SignInResponseAsync(email, password);
        response.EnsureSuccessStatusCode();
        return WithToken((await response.Content.ReadFromJsonAsync<SignInResponse>(Json))!.AccessToken);
    }

    protected Task<HttpClient> AdminAsync() => SignInAsync(AdminEmail);

    protected HttpClient WithToken(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Registers a new private customer, who pays by card, and signs them in.</summary>
    protected async Task<Customer> NewCustomerAsync()
    {
        var email = UniqueEmail("test");
        var response = await Http.PostAsJsonAsync("/api/auth/register", new RegisterCustomerRequest(
            "Test Person", email, DemoData.DemoPassword, new AddressDto("Street 1", "Belgrade", "11000", "Serbia")), Json);
        response.EnsureSuccessStatusCode();
        var session = (await response.Content.ReadFromJsonAsync<SignInResponse>(Json))!;
        return new Customer(WithToken(session.AccessToken), session.User.Id, session.User.ClientId!.Value, email);
    }

    /// <summary>An admin sets up a company and a login for it; the company's buyer signs in.</summary>
    protected async Task<Customer> NewCompanyCustomerAsync(decimal creditLimit)
    {
        var admin = await AdminAsync();
        var email = UniqueEmail("ap");
        var company = await admin.PostAsJsonAsync("/api/clients/companies", new RegisterCompanyRequest(
            "Test Company", email, new AddressDto("Street 1", "Belgrade", "11000", "Serbia"), "RS1", 30, creditLimit), Json);
        company.EnsureSuccessStatusCode();
        var clientId = (await company.Content.ReadFromJsonAsync<ClientDto>(Json))!.Id;

        var user = await admin.PostAsJsonAsync(
            "/api/users", new CreateUserRequest("Test Buyer", email, DemoData.DemoPassword, UserRole.Customer, clientId), Json);
        user.EnsureSuccessStatusCode();
        var userId = (await user.Content.ReadFromJsonAsync<UserDto>(Json))!.Id;

        return new Customer(await SignInAsync(email), userId, clientId, email);
    }

    protected async Task<ArticleDto> ArticleAsync(string sku)
    {
        var page = await Http.GetFromJsonAsync<PagedResult<ArticleDto>>($"/api/articles?search={sku}", Json);
        return page!.Items.Single(a => a.Sku == sku);
    }

    protected static async Task<HttpResponseMessage> AddToCartAsync(Customer customer, Guid articleId, int quantity) =>
        await customer.Http.PostAsJsonAsync("/api/me/cart/items", new AddCartItemRequest(articleId, quantity), Json);

    protected async Task<OrderDto> CheckoutAsync(Customer customer, string sku, int quantity)
    {
        (await AddToCartAsync(customer, (await ArticleAsync(sku)).Id, quantity)).EnsureSuccessStatusCode();
        var response = await customer.Http.PostAsync("/api/me/cart/checkout", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrderDto>(Json))!;
    }

    protected static async Task<JsonElement> ProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Json);
    }

    protected static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await ProblemAsync(response)).GetProperty("code").GetString();

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.com";
}
