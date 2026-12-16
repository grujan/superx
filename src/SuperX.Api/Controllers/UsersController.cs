using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuperX.Api.Security;
using SuperX.Application.Contracts;
using SuperX.Application.Users;

namespace SuperX.Api.Controllers;

/// <summary>User accounts: staff, and logins for company clients.</summary>
[Route("api/users")]
[Authorize(Policy = Permission.ManageUsers)]
public sealed class UsersController(UserService users) : ApiController
{
    [HttpGet]
    public Task<IReadOnlyList<UserDto>> List(CancellationToken ct) => users.ListAsync(ct);

    /// <summary>Creates an account. A customer account needs the client it shops for.</summary>
    [HttpPost]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken ct)
    {
        var user = await users.CreateAsync(request, ct);
        return Created($"/api/users/{user.Id}", user);
    }

    [HttpPost("{id:guid}/activate")]
    public Task<UserDto> Activate(Guid id, CancellationToken ct) =>
        users.SetActiveAsync(id, active: true, User.UserId(), ct);

    /// <summary>Locks the account out at once: it cannot sign in, and tokens it already has stop working.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<UserDto> Deactivate(Guid id, CancellationToken ct) =>
        users.SetActiveAsync(id, active: false, User.UserId(), ct);
}
