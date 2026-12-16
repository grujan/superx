namespace SuperX.Api.Security;

public static class SecurityHeaders
{
    /// <summary>
    /// Headers that stop browsers from guessing content types, framing the API or leaking URLs.
    /// The API only returns JSON, so it can be strict.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(next => context =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            return next(context);
        });
}
