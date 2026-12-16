using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Api.Security;
using SuperX.Application.Catalog;
using SuperX.Application.Contracts;
using SuperX.Application.Users;

namespace SuperX.Api.Controllers;

[Route("api/articles")]
[Authorize(Policy = Permission.ManageCatalog)]
public sealed class ArticlesController(CatalogService catalog) : ApiController
{
    /// <summary>
    /// Searches the catalog. Filters by name/SKU and category; paged. Open to everyone, but only
    /// staff who manage the catalog or the stock see hidden articles.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<PagedResult<ArticleDto>> Search([FromQuery] ArticleQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var mayIncludeInactive = User.HasPermission(Permission.ManageCatalog) || User.HasPermission(Permission.ManageStock);
        return catalog.SearchArticlesAsync(query with { IncludeInactive = query.IncludeInactive && mayIncludeInactive }, ct);
    }

    /// <summary>One article, with its available stock.</summary>
    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ArticleDto> Get(Guid id, CancellationToken ct) => catalog.GetArticleAsync(id, ct);

    /// <summary>Adds an article to the catalog (with empty stock).</summary>
    [HttpPost]
    [ProducesResponseType<ArticleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateArticleRequest request, CancellationToken ct)
    {
        var id = await catalog.CreateArticleAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id }, await catalog.GetArticleAsync(id, ct));
    }

    /// <summary>Changes the net price. Existing orders and invoices keep their price.</summary>
    [HttpPut("{id:guid}/price")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePrice(Guid id, ChangePriceRequest request, CancellationToken ct)
    {
        await catalog.ChangePriceAsync(id, request.Price, ct);
        return NoContent();
    }

    /// <summary>Shows the article in the shop again.</summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken ct)
    {
        await catalog.SetActiveAsync(id, active: true, ct);
        return NoContent();
    }

    /// <summary>Hides the article from the shop.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        await catalog.SetActiveAsync(id, active: false, ct);
        return NoContent();
    }
}
