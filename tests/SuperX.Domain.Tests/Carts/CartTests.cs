using SuperX.Domain.Carts;
using SuperX.Domain.Common;

namespace SuperX.Domain.Tests.Carts;

public class CartTests
{
    private readonly Cart _cart = new(Guid.NewGuid());

    [Fact]
    public void Adding_the_same_article_twice_increases_the_quantity()
    {
        var article = TestData.Article();

        _cart.Add(article, 2);
        _cart.Add(article, 3);

        var item = Assert.Single(_cart.Items);
        Assert.Equal(5, item.Quantity);
    }

    [Fact]
    public void Inactive_articles_cannot_be_added()
    {
        var article = TestData.Article();
        article.Deactivate();

        var ex = Assert.Throws<DomainException>(() => _cart.Add(article, 1));
        Assert.Equal("cart.article_unavailable", ex.Code);
    }

    [Fact]
    public void Quantity_per_article_is_limited()
    {
        var article = TestData.Article();
        _cart.Add(article, Cart.MaxQuantityPerArticle);

        Assert.Throws<DomainException>(() => _cart.Add(article, 1));
    }

    [Fact]
    public void Setting_quantity_to_zero_removes_the_item()
    {
        var article = TestData.Article();
        _cart.Add(article, 2);

        _cart.ChangeQuantity(article.Id, 0);

        Assert.True(_cart.IsEmpty);
    }
}
