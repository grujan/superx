using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Api.Security;
using SuperX.Application.Carts;
using SuperX.Application.Contracts;
using SuperX.Application.Ordering;

namespace SuperX.Api.Controllers;

/// <summary>The signed-in customer's cart. The client comes from the access token.</summary>
[Route("api/me/cart")]
[Authorize(Policy = SecuritySetup.CustomerPolicy)]
public sealed class CartController(CartService carts, CheckoutService checkout) : ApiController
{
    [HttpGet]
    public Task<CartDto> Get(CancellationToken ct) => carts.GetCartAsync(User.ClientId(), ct);

    /// <summary>Adds an article, or increases its quantity if it is already in the cart.</summary>
    [HttpPost("items")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<CartDto> AddItem(AddCartItemRequest request, CancellationToken ct) =>
        carts.AddItemAsync(User.ClientId(), request.ArticleId, request.Quantity, ct);

    /// <summary>Sets the quantity of an article in the cart. Zero removes it.</summary>
    [HttpPut("items/{articleId:guid}")]
    public Task<CartDto> ChangeQuantity(Guid articleId, ChangeCartQuantityRequest request, CancellationToken ct) =>
        carts.ChangeQuantityAsync(User.ClientId(), articleId, request.Quantity, ct);

    [HttpDelete("items/{articleId:guid}")]
    public Task<CartDto> RemoveItem(Guid articleId, CancellationToken ct) =>
        carts.RemoveItemAsync(User.ClientId(), articleId, ct);

    /// <summary>Turns the cart into an order and reserves the stock.</summary>
    [HttpPost("checkout")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Checkout(CancellationToken ct)
    {
        var order = await checkout.PlaceOrderAsync(User.ClientId(), ct);
        return Created("/api/me/orders", order);
    }
}
