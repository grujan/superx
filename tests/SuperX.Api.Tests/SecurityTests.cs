using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SuperX.Application.Contracts;
using SuperX.Domain.Ordering;
using SuperX.Infrastructure.Seeding;

namespace SuperX.Api.Tests;

/// <summary>Who may call what: sign-in, permissions per role, customers kept to their own data, rate limits.</summary>
[Collection(nameof(ShopApiCollection))]
public class SecurityTests(ShopApiFactory factory) : ApiTestBase(factory)
{
    private readonly ShopApiFactory _factory = factory;

    [Fact]
    public async Task Endpoints_need_a_signed_in_user()
    {
        var response = await Http.GetAsync("/api/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
        Assert.Equal("unauthorized", await CodeAsync(response));
    }

    [Fact]
    public async Task Customers_cannot_use_staff_endpoints()
    {
        var customer = await NewCustomerAsync();

        var response = await customer.Http.GetAsync("/api/orders");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("forbidden", await CodeAsync(response));
    }

    [Fact]
    public async Task Staff_have_no_cart()
    {
        var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/me/cart")).StatusCode);
    }

    [Fact]
    public async Task Each_role_may_do_only_its_own_work()
    {
        var sales = await SignInAsync(SalesEmail);
        var warehouse = await SignInAsync(WarehouseEmail);
        var order = await CheckoutAsync(await NewCustomerAsync(), "MOUSE-01", 1);

        Assert.Equal(HttpStatusCode.Forbidden, (await warehouse.PostAsync($"/api/orders/{order.Id}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await sales.PostAsync($"/api/orders/{order.Id}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync($"/api/orders/{order.Id}/ship", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await warehouse.PostAsync($"/api/orders/{order.Id}/ship", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await warehouse.GetAsync("/api/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task Customers_see_only_their_own_orders()
    {
        var ana = await NewCustomerAsync();
        var bob = await NewCustomerAsync();
        var anasOrder = await CheckoutAsync(ana, "MOUSE-01", 1);
        await CheckoutAsync(bob, "MOUSE-01", 1);

        var orders = await ana.Http.GetFromJsonAsync<PagedResult<OrderDto>>("/api/me/orders", Json);

        var only = Assert.Single(orders!.Items);
        Assert.Equal(anasOrder.Id, only.Id);
        Assert.Equal(OrderStatus.Pending, only.Status);
    }

    [Fact]
    public async Task Hidden_articles_are_shown_to_staff_only()
    {
        var admin = await AdminAsync();
        var article = await (await admin.PostAsJsonAsync("/api/articles", new CreateArticleRequest(
            $"HID-{Guid.NewGuid():N}"[..12], "Hidden thing", 10m, 0.20m, (await ArticleAsync("MOUSE-01")).CategoryId, 0, null), Json))
            .Content.ReadFromJsonAsync<ArticleDto>(Json);
        (await admin.PostAsync($"/api/articles/{article!.Id}/deactivate", null)).EnsureSuccessStatusCode();
        var url = $"/api/articles?search={article.Sku}&includeInactive=true";

        Assert.Empty((await Http.GetFromJsonAsync<PagedResult<ArticleDto>>(url, Json))!.Items);
        Assert.Single((await admin.GetFromJsonAsync<PagedResult<ArticleDto>>(url, Json))!.Items);
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_look_the_same()
    {
        var wrongPassword = await SignInResponseAsync(AdminEmail, "not-the-password");
        var unknownEmail = await SignInResponseAsync("nobody@superx.example", DemoData.DemoPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        var first = await ProblemAsync(wrongPassword);
        var second = await ProblemAsync(unknownEmail);
        Assert.Equal("auth.invalid_credentials", first.GetProperty("code").GetString());
        Assert.Equal(first.GetProperty("detail").GetString(), second.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_deactivated_user_is_locked_out_at_once()
    {
        var admin = await AdminAsync();
        var customer = await NewCustomerAsync();
        var profile = await customer.Http.GetFromJsonAsync<ProfileDto>("/api/me", Json);
        Assert.Equal(customer.ClientId, profile!.Client!.Id);

        (await admin.PostAsync($"/api/users/{customer.UserId}/deactivate", null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await customer.Http.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInResponseAsync(profile.User.Email, DemoData.DemoPassword)).StatusCode);
    }

    [Fact]
    public async Task Admins_cannot_lock_themselves_out()
    {
        var admin = await AdminAsync();
        var me = await admin.GetFromJsonAsync<ProfileDto>("/api/me", Json);

        var response = await admin.PostAsync($"/api/users/{me!.User.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("user.cannot_deactivate_self", await CodeAsync(response));
    }

    [Fact]
    public async Task Tokens_signed_with_another_key_are_rejected()
    {
        var forged = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "superx-api",
            Audience = "superx-web",
            Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["role"] = "Admin" },
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes("an-attacker-made-up-this-signing-key-0123")), SecurityAlgorithms.HmacSha256),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await WithToken(forged).GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await Http.GetAsync("/api/categories");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Too_many_sign_in_attempts_are_rejected_with_429()
    {
        await using var strict = _factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:AuthPerMinute", "2"));
        var http = strict.CreateClient();
        var attempt = new SignInRequest(AdminEmail, "guessing");

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync("/api/auth/login", attempt, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync("/api/auth/login", attempt, Json)).StatusCode);
        var blocked = await http.PostAsJsonAsync("/api/auth/login", attempt, Json);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.RetryAfter is not null);
        Assert.Equal("rate_limited", await CodeAsync(blocked));
    }
}
