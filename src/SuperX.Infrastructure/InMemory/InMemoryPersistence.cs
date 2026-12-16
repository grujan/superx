using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using SuperX.Application.Abstractions;
using SuperX.Application.Contracts;
using SuperX.Application.Events;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.InMemory;

/// <summary>
/// Holds every aggregate in memory for the life of the process; the console demo uses it so it
/// runs without a database. Aggregates are stored by reference, so changes are visible
/// immediately; there are no transactions or rollbacks.
/// </summary>
public sealed class InMemoryStore
{
    private readonly ConcurrentDictionary<Type, ConcurrentDictionary<Guid, AggregateRoot>> _sets = new();

    public ConcurrentDictionary<Guid, AggregateRoot> Set<T>()
        where T : AggregateRoot =>
        _sets.GetOrAdd(typeof(T), _ => new ConcurrentDictionary<Guid, AggregateRoot>());

    public IEnumerable<AggregateRoot> All => _sets.Values.SelectMany(set => set.Values);
}

public sealed class InMemoryRepository<T>(InMemoryStore store) : IRepository<T>
    where T : AggregateRoot
{
    private IEnumerable<T> Items => store.Set<T>().Values.Cast<T>();

    public Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(store.Set<T>().TryGetValue(id, out var item) ? (T)item : null);

    public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(predicate.Compile()));

    public Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<T>>([.. Filter(predicate)]);

    public Task<PagedResult<T>> PageAsync<TKey>(
        Expression<Func<T, bool>>? predicate,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (current, size) = Paging.Normalize(page, pageSize);
        var matches = Filter(predicate).AsQueryable();
        var ordered = descending ? matches.OrderByDescending(orderBy) : matches.OrderBy(orderBy);

        return Task.FromResult(new PagedResult<T>(
            [.. ordered.ThenBy(a => a.Id).Skip((current - 1) * size).Take(size)],
            current,
            size,
            matches.Count()));
    }

    public async IAsyncEnumerable<T> StreamAsync(
        Expression<Func<T, bool>>? predicate = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var item in Filter(predicate))
        {
            ct.ThrowIfCancellationRequested();
            await Task.Yield(); // behave like a real asynchronous source
            yield return item;
        }
    }

    public Task AddAsync(T aggregate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        if (!store.Set<T>().TryAdd(aggregate.Id, aggregate))
        {
            throw new InvalidOperationException($"{typeof(T).Name} {aggregate.Id} already exists.");
        }

        return Task.CompletedTask;
    }

    private IEnumerable<T> Filter(Expression<Func<T, bool>>? predicate) =>
        predicate is null ? Items : Items.Where(predicate.Compile());
}

/// <summary>Nothing to commit in memory; collects the domain events and publishes them.</summary>
public sealed class InMemoryUnitOfWork(InMemoryStore store, IDomainEventDispatcher dispatcher) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        var events = store.All
            .SelectMany(aggregate => aggregate.PullDomainEvents())
            .OrderBy(e => e.OccurredAt)
            .ToList();

        await dispatcher.DispatchAsync(events, ct);
    }
}

public sealed class InMemoryDocumentNumberGenerator : IDocumentNumberGenerator
{
    private readonly ConcurrentDictionary<(DocumentType Type, int Year), int> _counters = new();

    public Task<string> NextAsync(DocumentType type, DateTimeOffset at, CancellationToken ct = default)
    {
        // AddOrUpdate is atomic, so two concurrent orders can never get the same number.
        var next = _counters.AddOrUpdate((type, at.Year), 1, (_, current) => current + 1);
        return Task.FromResult(DocumentNumber.Format(type, at.Year, next));
    }
}
