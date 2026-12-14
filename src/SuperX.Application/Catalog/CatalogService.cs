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
    public async Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync(CancellationToken ct = default) =>
        [.. (await categories.ListAsync(ct: ct)).OrderBy(c => c.Name).Select(CategoryDto.From)];

    public async Task<Guid> CreateCategoryAsync(string name, CancellationToken ct = default)
    {
        var category = new Category(name);
        if (await categories.FirstOrDefaultAsync(c => c.Name == category.Name, ct) is not null)
        {
            throw new ConflictException($"Category '{category.Name}' already exists.");
        }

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

    public async Task<PagedResult<ArticleDto>> SearchArticlesAsync(ArticleQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var term = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim().ToLowerInvariant();
        var includeInactive = query.IncludeInactive;
        var categoryId = query.CategoryId;

        // Written so EF Core can translate it to SQL in PR 3 (ToLower + Contains → LIKE).
        var matches = await articles.ListAsync(
            a => (includeInactive || a.IsActive)
                && (categoryId == null || a.CategoryId == categoryId)
                && (term == null || a.Name.ToLower().Contains(term) || a.Sku.ToLower().Contains(term)),
            ct);

        var available = await AvailabilityAsync(matches.Select(a => a.Id), ct);
        return matches
            .OrderBy(a => a.Name)
            .Select(a => ArticleDto.From(a, available.GetValueOrDefault(a.Id)))
            .ToPagedResult(query.Page, query.PageSize);
    }

    public async Task<ArticleDto> GetArticleAsync(Guid articleId, CancellationToken ct = default)
    {
        var article = await articles.GetRequiredAsync(articleId, ct);
        var available = await AvailabilityAsync([articleId], ct);
        return ArticleDto.From(article, available.GetValueOrDefault(articleId));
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

    private async Task<Dictionary<Guid, int>> AvailabilityAsync(IEnumerable<Guid> articleIds, CancellationToken ct)
    {
        var ids = articleIds.ToList();
        return (await stock.ListAsync(s => ids.Contains(s.ArticleId), ct)).ToDictionary(s => s.ArticleId, s => s.Available);
    }
}
