using Microsoft.EntityFrameworkCore;
using Npgsql;
using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Events;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.Persistence;

/// <summary>
/// Saves everything the use case changed in one transaction, then publishes the domain events.
/// Events go out only after a successful save, so nobody hears about a change that was rolled back.
/// </summary>
internal sealed class EfUnitOfWork(ShopDbContext db, IDomainEventDispatcher dispatcher) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        var aggregates = db.ChangeTracker.Entries<AggregateRoot>().Select(e => e.Entity).ToList();

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflictException(
                "Someone else changed this data at the same time. Reload it and try again.",
                "concurrency_conflict",
                ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The services check for duplicates before saving; this catches two requests that
            // passed that check at the same moment.
            throw new ConflictException("A record with the same unique value already exists.", "conflict", ex);
        }

        var events = aggregates
            .SelectMany(aggregate => aggregate.PullDomainEvents())
            .OrderBy(e => e.OccurredAt)
            .ToList();

        await dispatcher.DispatchAsync(events, ct);
    }
}
