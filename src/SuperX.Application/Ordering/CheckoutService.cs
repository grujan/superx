using Microsoft.Extensions.Logging;
using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Carts;
using SuperX.Domain.Catalog;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Inventory;
using SuperX.Domain.Ordering;

namespace SuperX.Application.Ordering;

/// <summary>Turns a client's cart into an order and reserves the stock for it.</summary>
public sealed partial class CheckoutService(
    IRepository<Client> clients,
    IRepository<Cart> carts,
    IRepository<Article> articles,
    IRepository<StockItem> stock,
    IRepository<Order> orders,
    IDocumentNumberGenerator numbers,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<CheckoutService> logger)
{
    public async Task<OrderDto> PlaceOrderAsync(Guid clientId, CancellationToken ct = default)
    {
        var client = await clients.GetRequiredAsync(clientId, ct);
        var cart = await carts.FirstOrDefaultAsync(c => c.ClientId == clientId, ct);
        if (cart is null || cart.IsEmpty)
        {
            throw new DomainException("order.empty", "Your cart is empty.");
        }

        var articleIds = cart.Items.Select(i => i.ArticleId).ToList();
        var articleById = (await articles.ListAsync(a => articleIds.Contains(a.Id), ct)).ToDictionary(a => a.Id);
        var stockByArticle = await stock.GetForArticlesAsync(articleIds, ct);

        // Check every line before reserving anything, so a failure never leaves half the cart reserved.
        foreach (var item in cart.Items)
        {
            var stockItem = stockByArticle[item.ArticleId];
            if (!stockItem.CanReserve(item.Quantity))
            {
                throw new InsufficientStockException(stockItem.Sku, item.Quantity, stockItem.Available);
            }
        }

        var now = time.GetUtcNow();
        var number = await numbers.NextAsync(DocumentType.Order, now, ct);
        var order = Order.Place(
            number,
            client,
            [.. cart.Items.Select(i => new OrderItem(articleById[i.ArticleId], i.Quantity))],
            now);

        foreach (var line in order.Lines)
        {
            stockByArticle[line.ArticleId].Reserve(line.Quantity, order.Number, now);
        }

        cart.Clear();
        await orders.AddAsync(order, ct);
        await unitOfWork.SaveChangesAsync(ct);

        LogOrderPlaced(order.Number, client.Id, order.Totals.Gross);
        return OrderDto.From(order, client.Name);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderNumber} placed by client {ClientId} for {Total}")]
    private partial void LogOrderPlaced(string orderNumber, Guid clientId, Money total);
}
