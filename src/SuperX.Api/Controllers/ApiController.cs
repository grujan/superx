using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Abstractions;

namespace SuperX.Api.Controllers;

/// <summary>
/// Shared setup for every controller. <see cref="ApiControllerAttribute"/> gives automatic
/// 400 responses for invalid input, binding of the request body, and problem-details errors.
/// </summary>
[ApiController]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
public abstract class ApiController : ControllerBase
{
    /// <summary>Sends a generated file as a download, under its own file name.</summary>
    protected FileContentResult Download(DocumentFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
