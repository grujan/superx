namespace SuperX.Domain.Common;

/// <summary>
/// The entry point of a consistency boundary (an order with its lines, an invoice with its
/// payments, ...). Code outside the aggregate only talks to the root, and the root records
/// domain events describing what happened so other parts of the system can react.
/// </summary>
public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>Returns the recorded events and clears them, so each event is published once.</summary>
    public IReadOnlyList<IDomainEvent> PullDomainEvents()
    {
        var events = _domainEvents.ToList();
        _domainEvents.Clear();
        return events;
    }

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
