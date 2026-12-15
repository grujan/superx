using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using SuperX.Application.Billing;
using SuperX.Application.Carts;
using SuperX.Application.Catalog;
using SuperX.Application.Clients;
using SuperX.Application.Contracts;
using SuperX.Application.Inventory;
using SuperX.Application.Ordering;
using SuperX.Domain.Common;

namespace SuperX.Demo;

/// <summary>
/// Walks through the main business flows, calling the same application services the REST API
/// will use in PR 2.
/// </summary>
internal sealed class ShopScenario(
    CatalogService catalog,
    ClientService clients,
    CartService carts,
    CheckoutService checkout,
    OrderService orders,
    InventoryService inventory,
    BillingService billing,
    FakeTimeProvider clock)
{
    private sealed record Catalog(Guid Laptop, Guid Mouse, Guid Keyboard, Guid Book);

    public async Task RunAsync(CancellationToken ct)
    {
        Out.Title("SuperX shop: KR1 console demo");
        var stopwatch = Stopwatch.StartNew();

        var items = await SeedCatalogAsync(ct);
        var ana = await clients.RegisterIndividualAsync(
            new RegisterIndividualRequest("Ana Petrović", "ana@example.com", new AddressDto("Knez Mihailova 1", "Beograd", "11000", "Serbia")),
            ct);
        var acme = await clients.RegisterCompanyAsync(
            new RegisterCompanyRequest(
                "Acme d.o.o.",
                "billing@acme.example",
                new AddressDto("Bulevar Oslobođenja 10", "Novi Sad", "21000", "Serbia"),
                VatNumber: "RS101234567",
                PaymentTermDays: 15,
                CreditLimit: 3_000m),
            ct);
        Out.Info("Clients: Ana (pays by card), Acme d.o.o. (invoice, 15 days, credit limit 3,000.00 EUR)");

        Out.Step(1, "Ana buys a laptop and two mice, paying by card");
        await carts.AddItemAsync(ana, items.Laptop, 1, ct);
        var cart = await carts.AddItemAsync(ana, items.Mouse, 2, ct);
        foreach (var line in cart.Lines)
        {
            Out.Info($"{line.Quantity} x {line.Name,-22} {line.LineTotal,10:N2} EUR incl. VAT");
        }

        Out.Info($"Cart total: {cart.Total:N2} EUR");
        var anaOrder = await checkout.PlaceOrderAsync(ana, ct);
        Out.Ok($"Order {anaOrder.Number} placed ({anaOrder.Total:N2} EUR); stock reserved");
        var anaInvoice = await orders.ConfirmAsync(anaOrder.Id, ct);
        Out.Ok($"Staff confirmed {anaOrder.Number}: invoice {anaInvoice.InvoiceNumber} is {anaInvoice.InvoiceStatus} (card charged)");

        Out.Step(2, "Acme buys two laptops on credit");
        await carts.AddItemAsync(acme, items.Laptop, 2, ct);
        var acmeOrder = await checkout.PlaceOrderAsync(acme, ct);
        Out.Ok($"Order {acmeOrder.Number} placed ({acmeOrder.Total:N2} EUR)");
        var acmeInvoice = await orders.ConfirmAsync(acmeOrder.Id, ct);
        Out.Ok($"Invoice {acmeInvoice.InvoiceNumber}: {acmeInvoice.AmountDue:N2} EUR due on {acmeInvoice.DueDate:yyyy-MM-dd}");

        Out.Step(3, "Acme wants 10 keyboards, but only 5 are in stock");
        await carts.AddItemAsync(acme, items.Keyboard, 10, ct);
        await ExpectRejectionAsync(() => checkout.PlaceOrderAsync(acme, ct));
        var restocked = await inventory.RestockAsync(items.Keyboard, 20, "PO-2026-001", ct);
        Out.Ok($"Warehouse restocked {restocked.Sku}: {restocked.Available} available");
        var keyboardOrder = await checkout.PlaceOrderAsync(acme, ct);
        Out.Ok($"Order {keyboardOrder.Number} placed ({keyboardOrder.Total:N2} EUR)");
        Out.Info("Staff tries to confirm it, but Acme still owes for the laptops:");
        await ExpectRejectionAsync(() => orders.ConfirmAsync(keyboardOrder.Id, ct));
        Out.Info($"{keyboardOrder.Number} stays pending until Acme pays.");

        Out.Step(4, "Ana's order ships, then she returns one mouse");
        await orders.ShipAsync(anaOrder.Id, ct);
        Out.Ok($"{anaOrder.Number} shipped");
        var invoice = await billing.GetInvoiceAsync(anaInvoice.InvoiceId, ct);
        var mouseLine = invoice.Lines.Single(l => l.Sku == "MOUSE-01");
        var creditNote = await billing.IssueCreditNoteAsync(
            invoice.Id,
            new IssueCreditNoteRequest([new CreditNoteLineRequest(mouseLine.Id, 1)], "Returned: changed mind", ReturnToStock: true),
            ct);
        Out.Ok($"Credit note {creditNote.Number}: {creditNote.Total:N2} EUR; mouse back in stock, refunded to card");

        Out.Step(5, "Ana orders a book, then cancels before it ships");
        await carts.AddItemAsync(ana, items.Book, 1, ct);
        var bookOrder = await checkout.PlaceOrderAsync(ana, ct);
        var bookInvoice = await orders.ConfirmAsync(bookOrder.Id, ct);
        Out.Ok($"{bookOrder.Number} confirmed, invoice {bookInvoice.InvoiceNumber} {bookInvoice.InvoiceStatus}");
        var cancelNote = await orders.CancelAsync(bookOrder.Id, "Customer found it cheaper elsewhere", ct);
        Out.Ok($"{bookOrder.Number} cancelled: credit note {cancelNote?.Number} for {cancelNote?.Total:N2} EUR, refunded to card");

        Out.Step(6, "20 days later: Acme's invoice is overdue");
        clock.Advance(TimeSpan.FromDays(20));
        Out.Info($"Today is {clock.GetUtcNow():yyyy-MM-dd}");
        var reminders = await billing.SendOverdueRemindersAsync(ct);
        Out.Ok($"{reminders} overdue reminder(s) sent");
        await billing.RegisterBankPaymentAsync(acmeInvoice.InvoiceId, acmeInvoice.AmountDue, "Bank transfer 2026-12-21 / ACME", ct);
        Out.Ok($"Acme paid {acmeInvoice.InvoiceNumber}");
        var keyboardInvoice = await orders.ConfirmAsync(keyboardOrder.Id, ct);
        Out.Ok($"Now {keyboardOrder.Number} can be confirmed: invoice {keyboardInvoice.InvoiceNumber}, due {keyboardInvoice.DueDate:yyyy-MM-dd}");

        Out.Step(7, "Reports");
        Out.Info("Stock (streamed with IAsyncEnumerable):");
        await foreach (var row in inventory.StreamReportAsync(ct))
        {
            Out.Info($"  {row.Sku,-12} on hand {row.OnHand,3}  reserved {row.Reserved,3}  available {row.Available,3}{(row.IsLow ? "  LOW" : string.Empty)}");
        }

        Out.Info("Invoices:");
        foreach (var inv in (await billing.ListInvoicesAsync(ct: ct)).Items.OrderBy(i => i.Number, StringComparer.Ordinal))
        {
            Out.Info($"  {inv.Number}  {inv.ClientName,-14} {inv.Status,-9} total {inv.Total,9:N2}  credited {inv.Credited,7:N2}  due {inv.AmountDue,9:N2}");
        }

        Console.WriteLine();
        Out.Ok($"Done in {stopwatch.Elapsed.TotalSeconds:N1}s");
    }

    private async Task<Catalog> SeedCatalogAsync(CancellationToken ct)
    {
        var computers = await catalog.CreateCategoryAsync("Computers", ct);
        var accessories = await catalog.CreateCategoryAsync("Accessories", ct);
        var books = await catalog.CreateCategoryAsync("Books", ct);

        var laptop = await catalog.CreateArticleAsync(new("LAPTOP-14", "Laptop 14\"", 1_000m, 0.20m, computers, ReorderLevel: 3), ct);
        var mouse = await catalog.CreateArticleAsync(new("MOUSE-01", "Wireless mouse", 25m, 0.20m, accessories, ReorderLevel: 10), ct);
        var keyboard = await catalog.CreateArticleAsync(new("KEYB-01", "Mechanical keyboard", 60m, 0.20m, accessories, ReorderLevel: 5), ct);
        var book = await catalog.CreateArticleAsync(new("BOOK-CSHARP", "C# in Depth", 40m, 0.10m, books, ReorderLevel: 5), ct);

        // Sequential on purpose: these calls share one unit of work (later one EF Core DbContext),
        // which must never be used by two operations at the same time.
        foreach (var (articleId, quantity) in new[] { (laptop, 5), (mouse, 50), (keyboard, 5), (book, 30) })
        {
            await inventory.RestockAsync(articleId, quantity, "Opening stock", ct);
        }

        Out.Info("Catalog: laptop (5 in stock), mouse (50), keyboard (5), book (30)");
        return new Catalog(laptop, mouse, keyboard, book);
    }

    private static async Task ExpectRejectionAsync(Func<Task> action)
    {
        try
        {
            await action();
            Out.Rejected("Expected this to be rejected, but it succeeded!");
        }
        catch (DomainException ex)
        {
            Out.Rejected($"{ex.Message} [{ex.Code}]");
        }
    }
}
