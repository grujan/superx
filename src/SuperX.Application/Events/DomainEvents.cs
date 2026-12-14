using Microsoft.Extensions.Logging;
using SuperX.Domain.Common;

namespace SuperX.Application.Events;

public interface IDomainEventHandler
{
    bool CanHandle(IDomainEvent domainEvent);

    Task HandleAsync(IDomainEvent domainEvent, CancellationToken ct);
}

/// <summary>
/// Base class for handlers of one event type. The non-generic interface lets the dispatcher
/// keep all handlers in one list without reflection; this class does the type check and cast.
/// </summary>
public abstract class DomainEventHandler<TEvent> : IDomainEventHandler
    where TEvent : IDomainEvent
{
    public bool CanHandle(IDomainEvent domainEvent) => domainEvent is TEvent;

    public Task HandleAsync(IDomainEvent domainEvent, CancellationToken ct) => HandleEventAsync((TEvent)domainEvent, ct);

    protected abstract Task HandleEventAsync(TEvent domainEvent, CancellationToken ct);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IEnumerable<IDomainEvent> events, CancellationToken ct = default);
}

/// <summary>
/// Runs every handler for every event. Events are dispatched after the data is saved, so a
/// failing side effect (like a notification) is logged and must not undo the business change.
/// </summary>
public sealed partial class DomainEventDispatcher(
    IEnumerable<IDomainEventHandler> handlers,
    ILogger<DomainEventDispatcher> logger) : IDomainEventDispatcher
{
    public async Task DispatchAsync(IEnumerable<IDomainEvent> events, CancellationToken ct = default)
    {
        foreach (var domainEvent in events)
        {
            foreach (var handler in handlers.Where(h => h.CanHandle(domainEvent)))
            {
                try
                {
                    await handler.HandleAsync(domainEvent, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogHandlerFailed(ex, handler.GetType().Name, domainEvent.GetType().Name);
                }
            }
        }
    }

    // Source-generated logging: the message template is parsed once, at compile time.
    [LoggerMessage(Level = LogLevel.Error, Message = "{Handler} failed while handling {Event}")]
    private partial void LogHandlerFailed(Exception exception, string handler, string @event);
}
