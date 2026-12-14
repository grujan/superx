using SuperX.Domain.Common;

namespace SuperX.Domain.Inventory;

/// <summary>
/// Stock for one article. Placing an order <em>reserves</em> stock, shipping removes it from the
/// shelf, and cancelling releases the reservation. <see cref="Available"/> is what the shop can
/// still sell.
/// </summary>
public sealed class StockItem : AggregateRoot
{
    private readonly List<StockMovement> _movements = [];

    private StockItem() => Sku = string.Empty;

    public StockItem(Guid articleId, string sku, int reorderLevel = 0)
    {
        ArticleId = articleId;
        Sku = sku;
        ReorderLevel = Ensure.NotNegative(reorderLevel, "Reorder level");
    }

    public Guid ArticleId { get; private set; }
    public string Sku { get; private set; }
    public int OnHand { get; private set; }
    public int Reserved { get; private set; }

    /// <summary>When <see cref="Available"/> drops to this level, the warehouse is notified.</summary>
    public int ReorderLevel { get; private set; }

    public int Available => OnHand - Reserved;
    public bool IsLow => Available <= ReorderLevel;
    public IReadOnlyList<StockMovement> Movements => _movements.AsReadOnly();

    public bool CanReserve(int quantity) => quantity <= Available;

    public void Restock(int quantity, string reference, DateTimeOffset at)
    {
        Ensure.Positive(quantity, "Quantity");
        OnHand += quantity;
        Record(StockMovementType.Restock, quantity, reference, at);
    }

    public void Reserve(int quantity, string reference, DateTimeOffset at)
    {
        Ensure.Positive(quantity, "Quantity");
        if (!CanReserve(quantity))
        {
            throw new InsufficientStockException(Sku, quantity, Available);
        }

        var wasLow = IsLow;
        Reserved += quantity;
        Record(StockMovementType.Reservation, quantity, reference, at);

        // Notify only when crossing the threshold, not on every reservation after it.
        if (!wasLow && IsLow)
        {
            Raise(new StockLowEvent(ArticleId, Sku, Available, ReorderLevel, at));
        }
    }

    public void Release(int quantity, string reference, DateTimeOffset at)
    {
        Ensure.Positive(quantity, "Quantity");
        if (quantity > Reserved)
        {
            throw new DomainException("stock.release_exceeds_reserved", $"Cannot release {quantity} x {Sku}: only {Reserved} reserved.");
        }

        Reserved -= quantity;
        Record(StockMovementType.Release, quantity, reference, at);
    }

    public void Ship(int quantity, string reference, DateTimeOffset at)
    {
        Ensure.Positive(quantity, "Quantity");
        if (quantity > Reserved)
        {
            throw new DomainException("stock.ship_exceeds_reserved", $"Cannot ship {quantity} x {Sku}: only {Reserved} reserved.");
        }

        Reserved -= quantity;
        OnHand -= quantity;
        Record(StockMovementType.Shipment, quantity, reference, at);
    }

    /// <summary>Goods came back from a client (for example with a credit note).</summary>
    public void Return(int quantity, string reference, DateTimeOffset at)
    {
        Ensure.Positive(quantity, "Quantity");
        OnHand += quantity;
        Record(StockMovementType.Return, quantity, reference, at);
    }

    public void ChangeReorderLevel(int reorderLevel) =>
        ReorderLevel = Ensure.NotNegative(reorderLevel, "Reorder level");

    private void Record(StockMovementType type, int quantity, string reference, DateTimeOffset at) =>
        _movements.Add(new StockMovement(type, quantity, reference, at));
}

public enum StockMovementType
{
    Restock = 1,
    Reservation = 2,
    Release = 3,
    Shipment = 4,
    Return = 5,
}

/// <summary>An audit trail entry: every change to a stock level is recorded.</summary>
public sealed class StockMovement : Entity
{
    private StockMovement() => Reference = string.Empty;

    internal StockMovement(StockMovementType type, int quantity, string reference, DateTimeOffset occurredAt)
    {
        Type = type;
        Quantity = quantity;
        Reference = Ensure.NotEmpty(reference, "Reference", 64);
        OccurredAt = occurredAt;
    }

    public StockMovementType Type { get; private set; }
    public int Quantity { get; private set; }

    /// <summary>What caused the movement, for example an order or credit note number.</summary>
    public string Reference { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }
}

public sealed record StockLowEvent(Guid ArticleId, string Sku, int Available, int ReorderLevel, DateTimeOffset OccurredAt)
    : IDomainEvent;
