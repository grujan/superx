using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Carts;
using SuperX.Application.Contracts;
using SuperX.Application.Ordering;

namespace SuperX.Api.Controllers;

/// <summary>
/// A client's cart. Until authentication arrives (PR 4) the client is chosen by id in the URL;
/// after that these routes become <c>/api/me/cart</c> and use the signed-in user.
/// </summary>
[Route("api/clients/{clientId:guid}/cart")]
public sealed class CartController(CartService carts, CheckoutService checkout) : ApiController
{
    [HttpGet]
    public Task<CartDto> Get(Guid clientId, CancellationToken ct) => carts.GetCartAsync(clientId, ct);

    /// <summary>Adds an article, or increases its quantity if it is already in the cart.</summary>
    [HttpPost("items")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CartDto> AddItem(Guid clientId, AddCartItemRequest request, CancellationToken ct) =>
        carts.AddItemAsync(clientId, request.ArticleId, request.Quantity, ct);

    /// <summary>Sets the quantity of an article in the cart. Zero removes it.</summary>
    [HttpPut("items/{articleId:guid}")]
    public Task<CartDto> ChangeQuantity(Guid clientId, Guid articleId, ChangeCartQuantityRequest request, CancellationToken ct) =>
        carts.ChangeQuantityAsync(clientId, articleId, request.Quantity, ct);

    [HttpDelete("items/{articleId:guid}")]
    public Task<CartDto> RemoveItem(Guid clientId, Guid articleId, CancellationToken ct) =>
        carts.RemoveItemAsync(clientId, articleId, ct);

    /// <summary>Turns the cart into an order and reserves the stock.</summary>
    [HttpPost("checkout")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Checkout(Guid clientId, CancellationToken ct)
    {
        var order = await checkout.PlaceOrderAsync(clientId, ct);
        return Created($"/api/orders/{order.Id}", order);
    }
}
