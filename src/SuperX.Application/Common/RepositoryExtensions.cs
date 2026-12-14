using SuperX.Application.Abstractions;
using SuperX.Domain.Inventory;

namespace SuperX.Application.Common;

internal static class RepositoryExtensions
{
    public static async Task<T> GetRequiredAsync<T>(this IRepository<T> repository, Guid id, CancellationToken ct)
        where T : Domain.Common.AggregateRoot =>
        await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException(typeof(T).Name, id);

    /// <summary>Loads the stock items for the given articles, keyed by article id.</summary>
    public static async Task<Dictionary<Guid, StockItem>> GetForArticlesAsync(
        this IRepository<StockItem> stock,
        IEnumerable<Guid> articleIds,
        CancellationToken ct)
    {
        var ids = articleIds.Distinct().ToList();
        var items = (await stock.ListAsync(s => ids.Contains(s.ArticleId), ct)).ToDictionary(s => s.ArticleId);

        foreach (var id in ids.Where(id => !items.ContainsKey(id)))
        {
            throw new NotFoundException("Stock item for article", id);
        }

        return items;
    }
}
