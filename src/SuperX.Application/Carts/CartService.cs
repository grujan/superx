using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Carts;
using SuperX.Domain.Catalog;

namespace SuperX.Application.Carts;

public sealed class CartService(
    IRepository<Cart> carts,
    IRepository<Article> articles,
    IUnitOfWork unitOfWork)
{
    public async Task<CartDto> AddItemAsync(Guid clientId, Guid articleId, int quantity, CancellationToken ct = default)
    {
        var article = await articles.GetRequiredAsync(articleId, ct);
        var cart = await carts.FirstOrDefaultAsync(c => c.ClientId == clientId, ct);
        if (cart is null)
        {
            cart = new Cart(clientId);
            await carts.AddAsync(cart, ct);
        }

        cart.Add(article, quantity);
        await unitOfWork.SaveChangesAsync(ct);
        return await GetCartAsync(clientId, ct);
    }

    public async Task<CartDto> ChangeQuantityAsync(Guid clientId, Guid articleId, int quantity, CancellationToken ct = default)
    {
        var cart = await GetRequiredCartAsync(clientId, ct);
        cart.ChangeQuantity(articleId, quantity);
        await unitOfWork.SaveChangesAsync(ct);
        return await GetCartAsync(clientId, ct);
    }

    public async Task<CartDto> RemoveItemAsync(Guid clientId, Guid articleId, CancellationToken ct = default)
    {
        var cart = await GetRequiredCartAsync(clientId, ct);
        cart.Remove(articleId);
        await unitOfWork.SaveChangesAsync(ct);
        return await GetCartAsync(clientId, ct);
    }

    /// <summary>The cart priced at today's catalog prices.</summary>
    public async Task<CartDto> GetCartAsync(Guid clientId, CancellationToken ct = default)
    {
        var cart = await carts.FirstOrDefaultAsync(c => c.ClientId == clientId, ct);
        if (cart is null || cart.IsEmpty)
        {
            return CartDto.Empty;
        }

        var ids = cart.Items.Select(i => i.ArticleId).ToList();
        var articleById = (await articles.ListAsync(a => ids.Contains(a.Id), ct)).ToDictionary(a => a.Id);

        var lines = cart.Items
            .Select(item =>
            {
                var article = articleById[item.ArticleId];
                var net = article.Price * item.Quantity;
                return new CartLineDto(
                    article.Id,
                    article.Sku,
                    article.Name,
                    item.Quantity,
                    article.Price.Amount,
                    (net + article.VatRate.Of(net)).Amount);
            })
            .ToList();

        return new CartDto(lines, lines.Sum(l => l.LineTotal));
    }

    private async Task<Cart> GetRequiredCartAsync(Guid clientId, CancellationToken ct) =>
        await carts.FirstOrDefaultAsync(c => c.ClientId == clientId, ct)
        ?? throw new NotFoundException("Cart for client", clientId);
}
