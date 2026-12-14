using System.Linq.Expressions;
using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Catalog;
using SuperX.Domain.Common;
using SuperX.Domain.Inventory;

namespace SuperX.Application.Catalog;

public sealed class CatalogService(
    IRepository<Category> categories,
    IRepository<Article> articles,
    IRepository<StockItem> stock,
    IUnitOfWork unitOfWork)
{
    public async Task<Guid> CreateCategoryAsync(string name, CancellationToken ct = default)
    {
        var category = new Category(name);
        await categories.AddAsync(category, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return category.Id;
    }

    /// <summary>Creates the article together with an empty stock item, so it can be restocked right away.</summary>
    public async Task<Guid> CreateArticleAsync(CreateArticleRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await categories.GetRequiredAsync(request.CategoryId, ct);

        var sku = Article.NormalizeSku(request.Sku);
        if (await articles.FirstOrDefaultAsync(a => a.Sku == sku, ct) is not null)
        {
            throw new ConflictException($"An article with SKU {sku} already exists.");
        }

        var article = new Article(sku, request.Name, Money.Eur(request.Price), new VatRate(request.VatRate), request.CategoryId, request.Description);
        await articles.AddAsync(article, ct);
        await stock.AddAsync(new StockItem(article.Id, article.Sku, request.ReorderLevel), ct);
        await unitOfWork.SaveChangesAsync(ct);
        return article.Id;
    }

    public async Task<IReadOnlyList<ArticleDto>> ListArticlesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        Expression<Func<Article, bool>>? filter = includeInactive ? null : a => a.IsActive;
        var list = await articles.ListAsync(filter, ct);
        var available = (await stock.ListAsync(ct: ct)).ToDictionary(s => s.ArticleId, s => s.Available);

        return [.. list.OrderBy(a => a.Name).Select(a => ArticleDto.From(a, available.GetValueOrDefault(a.Id)))];
    }

    public async Task ChangePriceAsync(Guid articleId, decimal price, CancellationToken ct = default)
    {
        var article = await articles.GetRequiredAsync(articleId, ct);
        article.ChangePrice(Money.Eur(price));
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task SetActiveAsync(Guid articleId, bool active, CancellationToken ct = default)
    {
        var article = await articles.GetRequiredAsync(articleId, ct);
        if (active)
        {
            article.Activate();
        }
        else
        {
            article.Deactivate();
        }

        await unitOfWork.SaveChangesAsync(ct);
    }
}
