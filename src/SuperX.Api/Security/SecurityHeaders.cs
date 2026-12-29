namespace SuperX.Api.Security;

public static class SecurityHeaders
{
    /// <summary>
    /// Headers that stop browsers from guessing content types, framing the API, leaking URLs or
    /// running anything a response might contain. The API only returns JSON and PDFs, so it can be
    /// strict. Swagger UI (development only) is an HTML page with scripts, so it doesn't get the
    /// content security policy.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(next => context =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            if (!context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase))
            {
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            }

            return next(context);
        });
}
