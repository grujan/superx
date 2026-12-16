using System.ComponentModel.DataAnnotations;

namespace SuperX.Api.Security;

/// <summary>Request limits (section "RateLimiting"). Fixed windows of one minute.</summary>
public sealed class RateLimitingOptions
{
    public const string Section = "RateLimiting";

    /// <summary>Sign-in and registration attempts per IP address: slows down password guessing.</summary>
    [Range(1, 10_000)]
    public int AuthPerMinute { get; init; } = 10;

    /// <summary>All other requests per signed-in user, or per IP address for anonymous callers.</summary>
    [Range(1, 1_000_000)]
    public int RequestsPerMinute { get; init; } = 300;
}
