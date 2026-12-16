using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Catalog;
using SuperX.Application.Contracts;
using SuperX.Application.Users;

namespace SuperX.Api.Controllers;

[Route("api/categories")]
[Authorize(Policy = Permission.ManageCatalog)]
public sealed class CategoriesController(CatalogService catalog) : ApiController
{
    /// <summary>All categories, sorted by name.</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<IReadOnlyList<CategoryDto>> List(CancellationToken ct) => catalog.ListCategoriesAsync(ct);

    /// <summary>Creates a category.</summary>
    [HttpPost]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCategoryRequest request, CancellationToken ct)
    {
        var id = await catalog.CreateCategoryAsync(request.Name, ct);
        return Created($"/api/categories/{id}", new CategoryDto(id, request.Name.Trim()));
    }
}
