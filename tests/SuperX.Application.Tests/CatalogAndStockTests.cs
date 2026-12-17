using SuperX.Application.Abstractions;
using SuperX.Application.Carts;
using SuperX.Application.Catalog;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Application.Inventory;
using SuperX.Domain.Common;

namespace SuperX.Application.Tests;

/// <summary>The catalog, the cart and the warehouse.</summary>
public sealed class CatalogAndStockTests : ShopTests
{
    private CatalogService Catalog => Shop.Get<CatalogService>();

    [Fact]
    public async Task Search_ignores_case_and_hides_inactive_articles_unless_asked()
    {
        var keyboard = await Shop.ArticleAsync(name: "Mechanical Keyboard");
        var hidden = await Shop.ArticleAsync(name: "Old Keyboard");
        await Shop.ArticleAsync(name: "Mouse");
        await Catalog.SetActiveAsync(hidden, active: false);

        var shop = await Catalog.SearchArticlesAsync(new ArticleQuery("KEYBOARD"));
        var staff = await Catalog.SearchArticlesAsync(new ArticleQuery("keyboard", IncludeInactive: true));

        Assert.Equal(keyboard, Assert.Single(shop.Items).Id);
        Assert.Equal(2, staff.TotalCount);
    }

    [Fact]
    public async Task Skus_and_category_names_are_unique()
    {
        var categoryId = await Catalog.CreateCategoryAsync("Books");
        await Catalog.CreateArticleAsync(new CreateArticleRequest("book-1", "A book", 10m, 0.10m, categoryId));

        await Assert.ThrowsAsync<ConflictException>(() => Catalog.CreateCategoryAsync("Books"));
        await Assert.ThrowsAsync<ConflictException>(
            () => Catalog.CreateArticleAsync(new CreateArticleRequest("BOOK-1", "Same SKU", 10m, 0.10m, categoryId)));
        Assert.Single(await Catalog.ListCategoriesAsync());
    }

    [Fact]
    public async Task A_new_price_applies_to_new_orders_only()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync(price: 100m);
        var before = await Shop.OrderAsync(client, article);

        await Catalog.ChangePriceAsync(article, 50m);
        var after = await Shop.OrderAsync(client, article);

        Assert.Equal(120m, before.Total);
        Assert.Equal(60m, after.Total);
        Assert.Equal(50m, (await Catalog.GetArticleAsync(article)).Price);
    }

    [Fact]
    public async Task The_cart_adds_changes_and_removes_items_at_current_prices()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync(price: 10m);
        var other = await Shop.ArticleAsync(price: 5m);
        var cart = Shop.Get<CartService>();

        Assert.Same(CartDto.Empty, await cart.GetCartAsync(client));
        await cart.AddItemAsync(client, article, 1);
        await cart.AddItemAsync(client, other, 1);
        await cart.AddItemAsync(client, article, 2); // adds up: 3
        var changed = await cart.ChangeQuantityAsync(client, other, 4);
        Assert.Equal(60m, changed.Total); // (3 x 10 + 4 x 5) + 20% VAT

        await cart.ChangeQuantityAsync(client, other, 0);
        var removed = await cart.RemoveItemAsync(client, article);

        Assert.Empty(removed.Lines);
        Assert.Empty((await cart.RemoveItemAsync(client, article)).Lines); // removing twice is fine
        var error = await Assert.ThrowsAsync<DomainException>(() => cart.ChangeQuantityAsync(client, article, 1));
        Assert.Equal("cart.item_not_found", error.Code);
    }

    [Fact]
    public async Task A_hidden_article_cannot_be_put_in_the_cart()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync();
        await Catalog.SetActiveAsync(article, active: false);

        var error = await Assert.ThrowsAsync<DomainException>(() => Shop.Get<CartService>().AddItemAsync(client, article, 1));

        Assert.Equal("cart.article_unavailable", error.Code);
    }

    [Fact]
    public async Task The_warehouse_is_emailed_once_when_stock_runs_low()
    {
        var client = await Shop.CardClientAsync();
        var article = await Shop.ArticleAsync(stock: 5, reorderLevel: 3);

        await Shop.OrderAsync(client, article, 2); // 3 left: low
        await Shop.OrderAsync(client, article, 1); // still low, no second email

        var alert = Assert.Single(Shop.Mailbox.To(StaffMailboxes.Warehouse));
        Assert.StartsWith("Low stock", alert.Subject, StringComparison.Ordinal);
        var inventory = Shop.Get<InventoryService>();
        Assert.Equal(article, Assert.Single(await inventory.ListAsync(lowOnly: true)).ArticleId);

        await inventory.RestockAsync(article, 10, "PO-2");
        Assert.Empty(await inventory.ListAsync(lowOnly: true));
    }

    [Fact]
    public async Task The_stock_report_streams_every_article()
    {
        await Shop.ArticleAsync();
        await Shop.ArticleAsync();

        var report = new List<StockDto>();
        await foreach (var item in Shop.Get<InventoryService>().StreamReportAsync())
        {
            report.Add(item);
        }

        Assert.Equal(2, report.Count);
    }

    [Fact]
    public async Task Unknown_ids_are_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Catalog.GetArticleAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<NotFoundException>(() => Shop.Get<InventoryService>().RestockAsync(Guid.NewGuid(), 1, "PO"));
    }
}
