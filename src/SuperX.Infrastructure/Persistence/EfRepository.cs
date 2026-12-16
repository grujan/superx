using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using SuperX.Application.Abstractions;
using SuperX.Application.Contracts;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.Persistence;

/// <summary>
/// Reads aggregates through EF Core. Each aggregate's configuration marks its child collections
/// as auto-included, so every query returns whole aggregates. What is read is tracked, so the
/// unit of work saves any change made to it.
/// </summary>
internal sealed class EfRepository<T>(ShopDbContext db) : IRepository<T>
    where T : AggregateRoot
{
    public Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Set<T>().FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
        db.Set<T>().FirstOrDefaultAsync(predicate, ct);

    public async Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default) =>
        await Filter(predicate).ToListAsync(ct);

    public async Task<PagedResult<T>> PageAsync<TKey>(
        Expression<Func<T, bool>>? predicate,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (current, size) = Paging.Normalize(page, pageSize);
        var matches = Filter(predicate);
        var total = await matches.CountAsync(ct);

        // Sorting by id as well keeps the order stable when two rows share the sort key, so no
        // row shows up on two pages, or on none.
        var ordered = descending ? matches.OrderByDescending(orderBy) : matches.OrderBy(orderBy);
        var items = await ordered.ThenBy(a => a.Id).Skip((current - 1) * size).Take(size).ToListAsync(ct);

        return new PagedResult<T>(items, current, size, total);
    }

    public async IAsyncEnumerable<T> StreamAsync(
        Expression<Func<T, bool>>? predicate = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        // Not tracked: the change tracker would otherwise keep every row of the stream in memory.
        await foreach (var item in Filter(predicate).AsNoTracking().AsAsyncEnumerable().WithCancellation(ct))
        {
            yield return item;
        }
    }

    public Task AddAsync(T aggregate, CancellationToken ct = default)
    {
        db.Set<T>().Add(aggregate);
        return Task.CompletedTask;
    }

    private IQueryable<T> Filter(Expression<Func<T, bool>>? predicate) =>
        predicate is null ? db.Set<T>() : db.Set<T>().Where(predicate);
}
