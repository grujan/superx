namespace SuperX.Domain.Common;

/// <summary>Something that happened in the domain, named in the past tense (OrderPlaced, InvoicePaid, ...).</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
