namespace SuperX.Api.ErrorHandling;

/// <summary>
/// Gives every problem response a <c>code</c>, including the ones the
/// framework writes itself (401, 403, 404, 429, validation errors). A code set earlier, such as a
/// domain error code from <see cref="ApiExceptionHandler"/>, is kept.
/// </summary>
internal static class ProblemCodes
{
    public static void Add(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        problem.Extensions.TryAdd("code", problem.Status switch
        {
            StatusCodes.Status400BadRequest => "validation_failed",
            StatusCodes.Status401Unauthorized => "unauthorized",
            StatusCodes.Status403Forbidden => "forbidden",
            StatusCodes.Status404NotFound => "not_found",
            StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
            StatusCodes.Status429TooManyRequests => "rate_limited",
            _ => "error",
        });
    }
}
