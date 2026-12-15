using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;

using SuperX.Application.Contracts;

namespace SuperX.Api.Tests;

/// <summary>
/// Runs the real API in memory (no network, no ports) with the seeded demo data. Each test
/// registers its own client, so tests sharing one server don't affect each other.
/// </summary>
public abstract class ApiTestBase(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected HttpClient Http { get; } = factory.CreateClient();

    protected async Task<ArticleDto> ArticleAsync(string sku)
    {
        var page = await Http.GetFromJsonAsync<PagedResult<ArticleDto>>($"/api/articles?search={sku}", Json);
        return page!.Items.Single(a => a.Sku == sku);
    }

    protected async Task<Guid> NewIndividualAsync()
    {
        var response = await Http.PostAsJsonAsync("/api/clients/individuals", new RegisterIndividualRequest(
            "Test Person", $"test-{Guid.NewGuid():N}@example.com", new AddressDto("Street 1", "Belgrade", "11000", "Serbia")), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClientDto>(Json))!.Id;
    }

    protected async Task<Guid> NewCompanyAsync(decimal creditLimit)
    {
        var response = await Http.PostAsJsonAsync("/api/clients/companies", new RegisterCompanyRequest(
            "Test Company", $"ap-{Guid.NewGuid():N}@example.com", new AddressDto("Street 1", "Belgrade", "11000", "Serbia"), "RS1", 30, creditLimit), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClientDto>(Json))!.Id;
    }

    protected async Task<HttpResponseMessage> AddToCartAsync(Guid clientId, Guid articleId, int quantity) =>
        await Http.PostAsJsonAsync($"/api/clients/{clientId}/cart/items", new AddCartItemRequest(articleId, quantity), Json);

    protected async Task<OrderDto> CheckoutAsync(Guid clientId, string sku, int quantity)
    {
        (await AddToCartAsync(clientId, (await ArticleAsync(sku)).Id, quantity)).EnsureSuccessStatusCode();
        var response = await Http.PostAsync($"/api/clients/{clientId}/cart/checkout", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrderDto>(Json))!;
    }

    protected static async Task<JsonElement> ProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Json);
    }
}
