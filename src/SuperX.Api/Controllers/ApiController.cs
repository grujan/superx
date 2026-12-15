using Microsoft.AspNetCore.Mvc;

namespace SuperX.Api.Controllers;

/// <summary>
/// Shared setup for every controller. <see cref="ApiControllerAttribute"/> gives automatic
/// 400 responses for invalid input, binding of the request body, and problem-details errors.
/// </summary>
[ApiController]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
public abstract class ApiController : ControllerBase;
