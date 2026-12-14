using System.Linq.Expressions;
using SuperX.Domain.Common;

namespace SuperX.Application.Abstractions;

/// <summary>
/// Loads and stores aggregates. Predicates are expression trees, so the in-memory
/// implementation can compile them and EF Core (PR 3) can translate them to SQL.
/// </summary>
public interface IRepository<T>
    where T : AggregateRoot
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);

    /// <summary>Yields results one at a time instead of loading them all into a list first.</summary>
    IAsyncEnumerable<T> StreamAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);

    Task AddAsync(T aggregate, CancellationToken ct = default);
}

/// <summary>Commits all changes made in one use case, then publishes their domain events.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct = default);
}

public enum DocumentType
{
    Order,
    Invoice,
    CreditNote,
}

/// <summary>Hands out sequential, per-year document numbers such as INV-2026-00001.</summary>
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
