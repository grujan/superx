using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SuperX.Application;
using SuperX.Application.Abstractions;
using SuperX.Application.Carts;
using SuperX.Application.Catalog;
using SuperX.Application.Clients;
using SuperX.Application.Contracts;
using SuperX.Application.Inventory;
using SuperX.Application.Ordering;
using SuperX.Infrastructure;

namespace SuperX.Application.Tests;

/// <summary>
/// The application services wired as in production, but on the in-memory store, with a clock,
/// a mailbox and a card provider the test controls. Each test gets its own empty shop, so tests
/// run in parallel without Docker.
/// </summary>
public sealed class TestShop : IAsyncDisposable
{
    public static readonly AddressDto Address = new("Bulevar 1", "Belgrade", "11000", "Serbia");

    private readonly ServiceProvider _services;
    private readonly AsyncServiceScope _scope;
    private int _next;

    public TestShop()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<INotificationSender>(Mailbox);
        services.AddApplication();
        services.AddInMemoryInfrastructure();

        // Registered last, so it replaces the demo's card provider, which waits 250 ms per call.
        services.AddSingleton<IPaymentGateway>(Cards);

        _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        _scope = _services.CreateAsyncScope();
    }

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    public TestMailbox Mailbox { get; } = new();

    public TestCards Cards { get; } = new();

    public T Get<T>()
        where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    /// <summary>A new article in a new category, with this much stock on the shelf.</summary>
    public async Task<Guid> ArticleAsync(decimal price = 100m, int stock = 10, int reorderLevel = 2, string? name = null)
    {
        var n = Interlocked.Increment(ref _next);
        var catalog = Get<CatalogService>();
        var categoryId = await catalog.CreateCategoryAsync($"Category {n}");
        var articleId = await catalog.CreateArticleAsync(
            new CreateArticleRequest($"SKU-{n}", name ?? $"Article {n}", price, 0.20m, categoryId, reorderLevel));
        if (stock > 0)
        {
            await Get<InventoryService>().RestockAsync(articleId, stock, $"PO-{n}");
        }

        return articleId;
    }

    /// <summary>A private customer, who pays by card.</summary>
    public Task<Guid> CardClientAsync() =>
        Get<ClientService>().RegisterIndividualAsync(new RegisterIndividualRequest("Ana", NewEmail(), Address));

    /// <summary>A company, which pays invoices by bank transfer within its terms.</summary>
    public Task<Guid> CompanyAsync(decimal creditLimit = 10_000m, int paymentTermDays = 30) =>
        Get<ClientService>().RegisterCompanyAsync(
            new RegisterCompanyRequest("Acme", NewEmail(), Address, "RS1", paymentTermDays, creditLimit));

    public async Task<string> EmailOfAsync(Guid clientId) => (await Get<ClientService>().GetAsync(clientId)).Email;

    /// <summary>Puts the article in the client's cart and checks out.</summary>
    public async Task<OrderDto> OrderAsync(Guid clientId, Guid articleId, int quantity = 1)
    {
        await Get<CartService>().AddItemAsync(clientId, articleId, quantity);
        return await Get<CheckoutService>().PlaceOrderAsync(clientId);
    }

    public async Task<StockDto> StockOfAsync(Guid articleId) =>
        (await Get<InventoryService>().ListAsync()).Single(s => s.ArticleId == articleId);

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _services.DisposeAsync();
    }

    private string NewEmail() => $"client{Interlocked.Increment(ref _next)}@example.com";
}

/// <summary>Keeps every notification instead of sending it.</summary>
public sealed class TestMailbox : INotificationSender
{
    private readonly ConcurrentQueue<Notification> _sent = new();

    public IReadOnlyList<Notification> Sent => [.. _sent];

    public IReadOnlyList<Notification> To(string address) => [.. _sent.Where(n => n.To == address)];

    /// <summary>When set, every send fails with this, like a mail server that is down.</summary>
    public Exception? FailWith { get; set; }

    public Task SendAsync(Notification notification, CancellationToken ct = default)
    {
        if (FailWith is not null)
        {
            return Task.FromException(FailWith);
        }

        _sent.Enqueue(notification);
        return Task.CompletedTask;
    }
}

/// <summary>A card provider that answers at once, and declines when told to.</summary>
public sealed class TestCards : IPaymentGateway
{
    public bool Decline { get; set; }

    public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken ct = default) =>
        Task.FromResult(Decline ? PaymentResult.Failure("Card declined.") : PaymentResult.Success($"ch_{Guid.NewGuid():N}"));

    public Task<PaymentResult> RefundAsync(PaymentRequest request, CancellationToken ct = default) =>
        Task.FromResult(PaymentResult.Success($"re_{Guid.NewGuid():N}"));
}
