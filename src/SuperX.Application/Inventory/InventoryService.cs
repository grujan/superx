using System.Runtime.CompilerServices;
using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Inventory;

namespace SuperX.Application.Inventory;

public sealed class InventoryService(IRepository<StockItem> stock, IUnitOfWork unitOfWork, TimeProvider time)
{
    public async Task<StockDto> RestockAsync(Guid articleId, int quantity, string reference, CancellationToken ct = default)
    {
        var item = await stock.FirstOrDefaultAsync(s => s.ArticleId == articleId, ct)
            ?? throw new NotFoundException("Stock item for article", articleId);

        item.Restock(quantity, reference, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        return StockDto.From(item);
    }

    public async Task<IReadOnlyList<StockDto>> ListAsync(bool lowOnly = false, CancellationToken ct = default)
    {
        var items = await stock.ListAsync(ct: ct);
        return [.. items.Where(s => !lowOnly || s.IsLow).OrderBy(s => s.Sku).Select(StockDto.From)];
    }

    /// <summary>
    /// Yields the stock report row by row. With EF Core (PR 3) the rows stream from the database
    /// reader, so a huge report never has to fit in memory at once.
    /// </summary>
    public async IAsyncEnumerable<StockDto> StreamReportAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var item in stock.StreamAsync(ct: ct))
        {
            yield return StockDto.From(item);
        }
    }
}
