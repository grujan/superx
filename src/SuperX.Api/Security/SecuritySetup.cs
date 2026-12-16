using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SuperX.Application.Users;
using SuperX.Domain.Users;

namespace SuperX.Api.Security;

/// <summary>Who you are (JWT bearer), what you may do (permission policies) and how often (rate limits).</summary>
public static class SecuritySetup
{
    /// <summary>Rate-limit policy for sign-in and registration.</summary>
    public const string AuthRateLimit = "auth";

    /// <summary>Policy for a customer shopping for their own client: the <c>/api/me</c> routes.</summary>
    public const string CustomerPolicy = "customer";

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddApiSecurity(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<RateLimitingOptions>().BindConfiguration(RateLimitingOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<TokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                // Keep the short JWT claim names ("sub", "role", ...) instead of the long .NET ones.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = jwt.Value.Key(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = SuperXClaims.Name,
                    RoleClaimType = SuperXClaims.Role,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
                bearer.Events = new JwtBearerEvents { OnTokenValidated = RejectInactiveUsersAsync };
            });

        var authorization = services.AddAuthorizationBuilder()

            // Every endpoint needs a signed-in user unless it says [AllowAnonymous]: forgetting an
            // attribute locks an endpoint, it never opens one.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(CustomerPolicy, policy => policy
                .RequireRole(nameof(UserRole.Customer))
                .RequireClaim(SuperXClaims.ClientId));

        // One policy per permission, named after it: [Authorize(Policy = Permission.ShipOrders)].
        foreach (var permission in Permission.All)
        {
            authorization.AddPolicy(permission, policy =>
                policy.RequireRole(RolePermissions.With(permission).Select(role => role.ToString())));
        }

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteTooManyRequestsAsync;

            options.AddPolicy(AuthRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
                ClientIp(http),
                _ => PerMinute(Limits(http).AuthPerMinute)));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                RateLimitPartition.GetFixedWindowLimiter(
                    http.User.FindFirst(SuperXClaims.UserId)?.Value ?? ClientIp(http),
                    _ => PerMinute(Limits(http).RequestsPerMinute)));
        });

        return services;
    }

    /// <summary>A valid signature is not enough: the account must still exist and be active.</summary>
    private static async Task RejectInactiveUsersAsync(TokenValidatedContext context)
    {
        var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
        var active = Guid.TryParse(context.Principal?.FindFirst(SuperXClaims.UserId)?.Value, out var userId)
            && await auth.IsActiveAsync(userId, context.HttpContext.RequestAborted);
        if (!active)
        {
            context.Fail("The account is disabled.");
        }
    }

    private static RateLimitingOptions Limits(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

    private static string ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static FixedWindowRateLimiterOptions PerMinute(int permits) => new()
    {
        PermitLimit = permits,
        Window = Window,
        QueueLimit = 0,
    };

    private static async ValueTask WriteTooManyRequestsAsync(OnRejectedContext context, CancellationToken ct)
    {
        var http = context.HttpContext;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            http.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails =
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too many requests",
                Detail = "Too many requests. Please wait a moment and try again.",
            },
        });
    }
}
