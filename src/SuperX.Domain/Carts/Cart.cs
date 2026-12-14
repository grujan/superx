using SuperX.Domain.Catalog;
using SuperX.Domain.Common;

namespace SuperX.Domain.Carts;

/// <summary>
/// A client's shopping cart. It only remembers what and how many; prices are taken from the
/// catalog at checkout, so the client always pays the current price.
/// </summary>
public sealed class Cart : AggregateRoot
{
    public const int MaxQuantityPerArticle = 99;

    private readonly List<CartItem> _items = [];

    private Cart()
    {
    }

    public Cart(Guid clientId) => ClientId = clientId;

    public Guid ClientId { get; private set; }
    public IReadOnlyList<CartItem> Items => _items.AsReadOnly();
    public bool IsEmpty => _items.Count == 0;

    public void Add(Article article, int quantity)
    {
        ArgumentNullException.ThrowIfNull(article);
        Ensure.Positive(quantity, "Quantity");

        if (!article.IsActive)
        {
            throw new DomainException("cart.article_unavailable", $"{article.Name} is no longer available.");
        }

        var item = Find(article.Id);
        var newQuantity = (item?.Quantity ?? 0) + quantity;
        EnsureWithinLimit(newQuantity);

        if (item is null)
        {
            _items.Add(new CartItem(article.Id, newQuantity));
        }
        else
        {
            item.Quantity = newQuantity;
        }
    }

    /// <summary>Sets the quantity of an article already in the cart. Zero removes it.</summary>
    public void ChangeQuantity(Guid articleId, int quantity)
    {
        var item = Find(articleId)
            ?? throw new DomainException("cart.item_not_found", "That article is not in the cart.");

        if (quantity <= 0)
        {
            _items.Remove(item);
            return;
        }

        EnsureWithinLimit(quantity);
        item.Quantity = quantity;
    }

    public void Remove(Guid articleId) => _items.RemoveAll(i => i.ArticleId == articleId);

    public void Clear() => _items.Clear();

    private CartItem? Find(Guid articleId) => _items.Find(i => i.ArticleId == articleId);

    private static void EnsureWithinLimit(int quantity)
    {
        if (quantity > MaxQuantityPerArticle)
        {
            throw new DomainException("cart.quantity_limit", $"You can order at most {MaxQuantityPerArticle} of one article.");
        }
    }
}

public sealed class CartItem : Entity
{
    private CartItem()
    {
    }

    internal CartItem(Guid articleId, int quantity)
    {
        ArticleId = articleId;
        Quantity = quantity;
    }

    public Guid ArticleId { get; private set; }
    public int Quantity { get; internal set; }
}
