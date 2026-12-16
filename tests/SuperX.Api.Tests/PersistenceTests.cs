using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SuperX.Application.Abstractions;
using SuperX.Application.Catalog;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Application.Inventory;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Inventory;
using SuperX.Infrastructure.Persistence;

namespace SuperX.Api.Tests;

/// <summary>
/// What only a real database can show: the schema, and what happens when two requests change
/// the same rows at once. Each scope stands for one request with its own DbContext.
/// </summary>
[Collection(nameof(ShopApiCollection))]
public class PersistenceTests(ShopApiFactory factory)
{
    [Fact]
    public async Task The_migrations_match_the_model()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges(), "The model changed: add a migration.");
    }

    [Fact]
    public async Task Saving_stock_that_someone_else_changed_first_is_a_concurrency_conflict()
    {
        var articleId = await NewArticleWithStockAsync(quantity: 5);

        await using var first = factory.Services.CreateAsyncScope();
        await using var second = factory.Services.CreateAsyncScope();
        var firstItem = await StockOfAsync(first, articleId);
        var secondItem = await StockOfAsync(second, articleId);

        // Both read 5 available; together they would reserve 8.
        firstItem.Reserve(4, "SO-TEST-1", DateTimeOffset.UtcNow);
        secondItem.Reserve(4, "SO-TEST-2", DateTimeOffset.UtcNow);

        await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        var conflict = await Assert.ThrowsAsync<ConflictException>(
            () => second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

        Assert.Equal("concurrency_conflict", conflict.Code);
        await using var check = factory.Services.CreateAsyncScope();
        Assert.Equal(4, (await StockOfAsync(check, articleId)).Reserved);
    }

    [Fact]
    public async Task Two_clients_with_the_same_email_saved_at_once_is_a_conflict()
    {
        var email = new EmailAddress($"race-{Guid.NewGuid():N}@example.com");
        var address = new Address("Street 1", "Belgrade", "11000", "Serbia");

        await using var first = factory.Services.CreateAsyncScope();
        await using var second = factory.Services.CreateAsyncScope();
        await first.ServiceProvider.GetRequiredService<IRepository<Client>>().AddAsync(Client.Individual("First", email, address));
        await second.ServiceProvider.GetRequiredService<IRepository<Client>>().AddAsync(Client.Individual("Second", email, address));

        await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        var conflict = await Assert.ThrowsAsync<ConflictException>(
            () => second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

        Assert.Equal("conflict", conflict.Code);
    }

    private async Task<Guid> NewArticleWithStockAsync(int quantity)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var category = (await catalog.ListCategoriesAsync())[0];

        var articleId = await catalog.CreateArticleAsync(new CreateArticleRequest(
            $"T-{Guid.NewGuid():N}"[..12], "Test article", 10m, 0.20m, category.Id, 0, null));
        await scope.ServiceProvider.GetRequiredService<InventoryService>().RestockAsync(articleId, quantity, "Test stock");
        return articleId;
    }

    private static async Task<StockItem> StockOfAsync(AsyncServiceScope scope, Guid articleId) =>
        (await scope.ServiceProvider.GetRequiredService<IRepository<StockItem>>().FirstOrDefaultAsync(s => s.ArticleId == articleId))!;
}
