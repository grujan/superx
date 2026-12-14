using SuperX.Domain.Catalog;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;

namespace SuperX.Domain.Ordering;

public enum OrderStatus
{
    /// <summary>Placed by the client, stock reserved, waiting for staff.</summary>
    Pending = 1,

    /// <summary>Accepted by staff and invoiced.</summary>
    Confirmed = 2,

    /// <summary>Left the warehouse. Can no longer be cancelled, only credited.</summary>
    Shipped = 3,

    Cancelled = 4,
}

/// <summary>An article and quantity to put on a new order.</summary>
public readonly record struct OrderItem(Article Article, int Quantity);

/// <summary>
/// A client's order. Lifecycle: Pending → Confirmed → Shipped, or Pending/Confirmed → Cancelled.
/// </summary>
public sealed class Order : AggregateRoot
{
    private readonly List<OrderLine> _lines = [];

    private Order()
    {
        Number = string.Empty;
        ShippingAddress = null!;
    }

    private Order(string number, Guid clientId, Address shippingAddress, DateTimeOffset placedAt)
    {
        Number = Ensure.NotEmpty(number, "Order number", 32);
        ClientId = clientId;
        ShippingAddress = shippingAddress;
        PlacedAt = placedAt;
        Status = OrderStatus.Pending;
    }

    public string Number { get; private set; }
    public Guid ClientId { get; private set; }
    public OrderStatus Status { get; private set; }
    public Address ShippingAddress { get; private set; }
    public DateTimeOffset PlacedAt { get; private set; }
    public DateTimeOffset? ConfirmedAt { get; private set; }
    public DateTimeOffset? ShippedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancellationReason { get; private set; }

    public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();
    public DocumentTotals Totals => DocumentTotals.Of(_lines);

    public static Order Place(
        string number,
        Client client,
        IReadOnlyCollection<OrderItem> items,
        DateTimeOffset now,
        Address? shippingAddress = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(items);

        client.EnsureCanOrder();
        if (items.Count == 0)
        {
            throw new DomainException("order.empty", "An order needs at least one item.");
        }

        var order = new Order(number, client.Id, shippingAddress ?? client.BillingAddress, now);

        // The same article twice becomes one line with the combined quantity.
        foreach (var group in items.GroupBy(i => i.Article.Id))
        {
            var article = group.First().Article;
            if (!article.IsActive)
            {
                throw new DomainException("order.article_unavailable", $"{article.Name} is no longer available.");
            }

            order._lines.Add(new OrderLine(article, group.Sum(i => i.Quantity)));
        }

        order.Raise(new OrderPlacedEvent(order.Id, order.Number, client.Id, order.Totals.Gross, now));
        return order;
    }

    public void Confirm(DateTimeOffset now)
    {
        EnsureStatus(OrderStatus.Pending, "confirm");
        Status = OrderStatus.Confirmed;
        ConfirmedAt = now;
        Raise(new OrderConfirmedEvent(Id, Number, ClientId, now));
    }

    public void Ship(DateTimeOffset now)
    {
        EnsureStatus(OrderStatus.Confirmed, "ship");
        Status = OrderStatus.Shipped;
        ShippedAt = now;
        Raise(new OrderShippedEvent(Id, Number, ClientId, now));
    }

    public void Cancel(string reason, DateTimeOffset now)
    {
        if (Status is OrderStatus.Shipped or OrderStatus.Cancelled)
        {
            throw new InvalidStatusTransitionException("order", Status.ToString(), "cancel");
        }

        var wasConfirmed = Status == OrderStatus.Confirmed;
        CancellationReason = Ensure.NotEmpty(reason, "Cancellation reason", 500);
        Status = OrderStatus.Cancelled;
        CancelledAt = now;
        Raise(new OrderCancelledEvent(Id, Number, ClientId, CancellationReason, wasConfirmed, now));
    }

    private void EnsureStatus(OrderStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new InvalidStatusTransitionException("order", Status.ToString(), action);
        }
    }
}

public sealed class OrderLine : DocumentLine
{
    private OrderLine()
    {
    }

    internal OrderLine(Article article, int quantity)
        : base(article.Id, article.Sku, article.Name, article.Price, article.VatRate, quantity)
    {
    }
}

public sealed record OrderPlacedEvent(Guid OrderId, string Number, Guid ClientId, Money Total, DateTimeOffset OccurredAt)
    : IDomainEvent;

public sealed record OrderConfirmedEvent(Guid OrderId, string Number, Guid ClientId, DateTimeOffset OccurredAt)
    : IDomainEvent;

public sealed record OrderShippedEvent(Guid OrderId, string Number, Guid ClientId, DateTimeOffset OccurredAt)
    : IDomainEvent;

public sealed record OrderCancelledEvent(
    Guid OrderId,
    string Number,
    Guid ClientId,
    string Reason,
    bool WasConfirmed,
    DateTimeOffset OccurredAt) : IDomainEvent;
