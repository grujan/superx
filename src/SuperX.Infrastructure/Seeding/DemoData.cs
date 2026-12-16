using Microsoft.Extensions.DependencyInjection;
using SuperX.Application.Carts;
using SuperX.Application.Catalog;
using SuperX.Application.Clients;
using SuperX.Application.Contracts;
using SuperX.Application.Inventory;
using SuperX.Application.Ordering;
using SuperX.Application.Users;
using SuperX.Domain.Users;

namespace SuperX.Infrastructure.Seeding;

/// <summary>
/// Fills an empty shop with a catalog, clients and a few orders in different states, so the API
/// and the Angular app have something to show. It goes through the normal application services,
/// so all business rules and events apply.
/// </summary>
public static class DemoData
{
    private sealed record ArticleSeed(
        string Sku,
        string Name,
        decimal Price,
        decimal Vat,
        string Category,
        int Stock,
        int ReorderLevel,
        string Description);

    private static readonly ArticleSeed[] Articles =
    [
        new("LAPTOP-14", "Laptop 14\" Pro", 1_000m, 0.20m, "Computers", 8, 3, "14\" 2.8K display, 16 GB RAM, 1 TB SSD."),
        new("LAPTOP-16", "Laptop 16\" Studio", 1_600m, 0.20m, "Computers", 4, 2, "16\" mini-LED display, 32 GB RAM, dedicated GPU."),
        new("MINI-PC", "Mini PC", 450m, 0.20m, "Computers", 10, 3, "Small, silent desktop for the office."),
        new("MON-27-4K", "27\" 4K monitor", 380m, 0.20m, "Monitors", 12, 4, "IPS panel, USB-C with 90 W charging."),
        new("MON-34-UW", "34\" ultrawide monitor", 520m, 0.20m, "Monitors", 3, 3, "3440×1440, 144 Hz, curved."),
        new("MOUSE-01", "Wireless mouse", 25m, 0.20m, "Accessories", 60, 10, "Ergonomic, silent clicks, 70-day battery."),
        new("KEYB-01", "Mechanical keyboard", 60m, 0.20m, "Accessories", 25, 5, "Hot-swappable switches, backlit."),
        new("HEADSET-01", "Noise-cancelling headset", 140m, 0.20m, "Accessories", 15, 5, "Bluetooth, 30 h battery, boom mic."),
        new("USB-HUB", "USB-C hub", 35m, 0.20m, "Accessories", 40, 8, "HDMI, 3× USB-A, SD card, 100 W pass-through."),
        new("WEBCAM-4K", "4K webcam", 90m, 0.20m, "Accessories", 2, 3, "Autofocus, privacy shutter."),
        new("BOOK-CSHARP", "C# in Depth", 40m, 0.10m, "Books", 30, 5, "Jon Skeet's deep dive into the C# language."),
        new("BOOK-DDD", "Domain-Driven Design", 55m, 0.10m, "Books", 20, 5, "Eric Evans' classic on modelling complex domains."),
        new("BOOK-CLEAN", "Clean Architecture", 35m, 0.10m, "Books", 25, 5, "Robert C. Martin on structuring software."),
    ];

    /// <summary>The password of every demo account. Demo data only: never seed a real system.</summary>
    public const string DemoPassword = "Demo123!";

    private static readonly (string Name, string Email, UserRole Role)[] Staff =
    [
        ("Ada Admin", "admin@superx.example", UserRole.Admin),
        ("Sara Sales", "sales@superx.example", UserRole.Sales),
        ("Vuk Warehouse", "warehouse@superx.example", UserRole.Warehouse),
    ];

    public static async Task SeedDemoDataAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await SeedShopAsync(services, ct);
        await SeedUsersAsync(services, ct);
    }

    /// <summary>Staff accounts, and a login for every client, named and addressed like the client.</summary>
    private static async Task SeedUsersAsync(IServiceProvider services, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserService>();
        if ((await users.ListAsync(ct)).Count > 0)
        {
            return;
        }

        foreach (var (name, email, role) in Staff)
        {
            await users.CreateAsync(new CreateUserRequest(name, email, DemoPassword, role), ct);
        }

        foreach (var client in await scope.ServiceProvider.GetRequiredService<ClientService>().ListAsync(ct))
        {
            await users.CreateAsync(new CreateUserRequest(client.Name, client.Email, DemoPassword, UserRole.Customer, client.Id), ct);
        }
    }

    private static async Task SeedShopAsync(IServiceProvider services, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var catalog = provider.GetRequiredService<CatalogService>();
        var inventory = provider.GetRequiredService<InventoryService>();
        var clients = provider.GetRequiredService<ClientService>();
        var carts = provider.GetRequiredService<CartService>();
        var checkout = provider.GetRequiredService<CheckoutService>();
        var orders = provider.GetRequiredService<OrderService>();

        if ((await catalog.ListCategoriesAsync(ct)).Count > 0)
        {
            return; // already seeded
        }

        var categoryIds = new Dictionary<string, Guid>();
        foreach (var name in Articles.Select(a => a.Category).Distinct())
        {
            categoryIds[name] = await catalog.CreateCategoryAsync(name, ct);
        }

        var articleIds = new Dictionary<string, Guid>();
        foreach (var seed in Articles)
        {
            var id = await catalog.CreateArticleAsync(
                new CreateArticleRequest(seed.Sku, seed.Name, seed.Price, seed.Vat, categoryIds[seed.Category], seed.ReorderLevel, seed.Description),
                ct);
            await inventory.RestockAsync(id, seed.Stock, "Opening stock", ct);
            articleIds[seed.Sku] = id;
        }

        var ana = await clients.RegisterIndividualAsync(
            new RegisterIndividualRequest("Ana Petrović", "ana@example.com", new AddressDto("Knez Mihailova 1", "Beograd", "11000", "Serbia")), ct);
        var marko = await clients.RegisterIndividualAsync(
            new RegisterIndividualRequest("Marko Jovanović", "marko@example.com", new AddressDto("Zmaj Jovina 5", "Novi Sad", "21000", "Serbia")), ct);
        var acme = await clients.RegisterCompanyAsync(
            new RegisterCompanyRequest("Acme d.o.o.", "billing@acme.example", new AddressDto("Bulevar Oslobođenja 10", "Novi Sad", "21000", "Serbia"), "RS101234567", 15, 3_000m), ct);
        var globex = await clients.RegisterCompanyAsync(
            new RegisterCompanyRequest("Globex Corporation", "ap@globex.example", new AddressDto("Terazije 23", "Beograd", "11000", "Serbia"), "RS109876543", 30, 10_000m), ct);

        async Task<Guid> OrderAsync(Guid clientId, params (string Sku, int Quantity)[] items)
        {
            foreach (var (sku, quantity) in items)
            {
                await carts.AddItemAsync(clientId, articleIds[sku], quantity, ct);
            }

            return (await checkout.PlaceOrderAsync(clientId, ct)).Id;
        }

        // Ana: paid by card and shipped.
        var anaOrder = await OrderAsync(ana, ("LAPTOP-14", 1), ("MOUSE-01", 1));
        await orders.ConfirmAsync(anaOrder, ct);
        await orders.ShipAsync(anaOrder, ct);

        // Acme: confirmed on credit, invoice open.
        await orders.ConfirmAsync(await OrderAsync(acme, ("MON-27-4K", 2), ("USB-HUB", 2)), ct);

        // Waiting for staff.
        await OrderAsync(marko, ("HEADSET-01", 1), ("WEBCAM-4K", 1));
        await OrderAsync(globex, ("KEYB-01", 5), ("MOUSE-01", 5), ("BOOK-DDD", 2));
    }
}
