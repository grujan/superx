using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SuperX.Application.Common;
using SuperX.Domain.Common;

namespace SuperX.Api.ErrorHandling;

/// <summary>
/// Turns exceptions into RFC 7807 problem responses, so every error has the same JSON shape:
/// <c>{ type, title, status, detail, code, traceId }</c>. Clients can switch on <c>code</c>.
/// </summary>
internal sealed partial class ApiExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, code) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not found", "not_found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict", "conflict"),
            InvalidStatusTransitionException e => (StatusCodes.Status409Conflict, "Invalid state", e.Code),
            DomainException e => (StatusCodes.Status422UnprocessableEntity, "Business rule violated", e.Code),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error", "internal_error"),
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(exception, httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,

                // Never leak internals (stack traces, SQL, ...) for unexpected errors.
                Detail = status == StatusCodes.Status500InternalServerError
                    ? "Something went wrong. Please try again later."
                    : exception.Message,
                Extensions = { ["code"] = code },
            },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for {Method} {Path}")]
    private partial void LogUnhandled(Exception exception, string method, string path);
}
