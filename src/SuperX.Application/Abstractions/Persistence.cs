using System.Linq.Expressions;
using SuperX.Application.Contracts;
using SuperX.Domain.Common;

namespace SuperX.Application.Abstractions;

/// <summary>
/// Loads and stores whole aggregates. Predicates are expression trees, so EF Core can translate
/// them to SQL and the in-memory implementation can compile them. Keep them to plain comparisons
/// on stored properties: a computed property such as <c>Invoice.AmountDue</c> has no column.
/// </summary>
public interface IRepository<T>
    where T : AggregateRoot
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);

    /// <summary>
    /// One page of the matches in <paramref name="orderBy"/> order, and how many match in total.
    /// Only that page is read from the database.
    /// </summary>
    Task<PagedResult<T>> PageAsync<TKey>(
        Expression<Func<T, bool>>? predicate,
        Expression<Func<T, TKey>> orderBy,
        bool descending,
        int page,
        int pageSize,
        CancellationToken ct = default);

    /// <summary>
    /// Yields results one at a time instead of loading them all into a list first. The results
    /// are read-only: changes to them are not saved.
    /// </summary>
    IAsyncEnumerable<T> StreamAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);

    Task AddAsync(T aggregate, CancellationToken ct = default);
}

/// <summary>Commits all changes made in one use case, then publishes their domain events.</summary>
public interface IUnitOfWork
{
    /// <exception cref="Common.ConflictException">Someone else saved a change to the same data first.</exception>
    Task SaveChangesAsync(CancellationToken ct = default);
}

public enum DocumentType
{
    Order,
    Invoice,
    CreditNote,
}

/// <summary>
/// Hands out sequential, per-year document numbers such as INV-2026-00001. The database
/// implementation uses a number up only when the unit of work saves, so invoices have no gaps.
/// </summary>
public interface IDocumentNumberGenerator
{
    Task<string> NextAsync(DocumentType type, DateTimeOffset at, CancellationToken ct = default);
}

public static class DocumentNumber
{
    public static string Format(DocumentType type, int year, int sequence)
    {
        var prefix = type switch
        {
            DocumentType.Order => "SO",
            DocumentType.Invoice => "INV",
            DocumentType.CreditNote => "CN",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown document type."),
        };

        return $"{prefix}-{year}-{sequence:D5}";
    }
}
