using SuperX.Domain.Common;
using SuperX.Domain.Inventory;

namespace SuperX.Domain.Tests.Inventory;

public class StockItemTests
{
    private static StockItem StockOf(int onHand, int reorderLevel = 0)
    {
        var item = new StockItem(Guid.NewGuid(), "ART-001", reorderLevel);
        item.Restock(onHand, "Opening stock", TestData.Now);
        return item;
    }

    [Fact]
    public void Reserving_more_than_available_is_rejected()
    {
        var item = StockOf(onHand: 5);
        item.Reserve(3, "SO-1", TestData.Now);

        var ex = Assert.Throws<InsufficientStockException>(() => item.Reserve(3, "SO-2", TestData.Now));

        Assert.Equal(2, ex.Available);
        Assert.Equal(3, item.Reserved);
    }

    [Fact]
    public void Shipping_takes_goods_off_the_shelf_and_out_of_the_reservation()
    {
        var item = StockOf(onHand: 10);
        item.Reserve(4, "SO-1", TestData.Now);

        item.Ship(4, "SO-1", TestData.Now);

        Assert.Equal(6, item.OnHand);
        Assert.Equal(0, item.Reserved);
        Assert.Equal(6, item.Available);
    }

    [Fact]
    public void Releasing_more_than_reserved_is_rejected()
    {
        var item = StockOf(onHand: 10);
        item.Reserve(2, "SO-1", TestData.Now);

        Assert.Throws<DomainException>(() => item.Release(3, "SO-1", TestData.Now));
    }

    [Fact]
    public void Low_stock_is_reported_once_when_crossing_the_reorder_level()
    {
        var item = StockOf(onHand: 10, reorderLevel: 5);

        item.Reserve(4, "SO-1", TestData.Now); // 6 left: fine
        item.Reserve(2, "SO-2", TestData.Now); // 4 left: crossed
        item.Reserve(1, "SO-3", TestData.Now); // 3 left: already low

        var lowEvent = Assert.Single(item.PullDomainEvents().OfType<StockLowEvent>());
        Assert.Equal(4, lowEvent.Available);
    }

    [Fact]
    public void Every_change_is_recorded_as_a_movement()
    {
        var item = StockOf(onHand: 10);
        item.Reserve(2, "SO-1", TestData.Now);
        item.Ship(2, "SO-1", TestData.Now);
        item.Return(1, "CN-1", TestData.Now);

        Assert.Equal(
            [StockMovementType.Restock, StockMovementType.Reservation, StockMovementType.Shipment, StockMovementType.Return],
            item.Movements.Select(m => m.Type));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Quantities_must_be_positive(int quantity) =>
        Assert.Throws<DomainException>(() => StockOf(onHand: 10).Reserve(quantity, "SO-1", TestData.Now));
}
