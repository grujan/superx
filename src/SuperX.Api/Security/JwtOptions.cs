using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace SuperX.Api.Security;

/// <summary>
/// How the API signs and checks its access tokens (section "Jwt"). Outside development the
/// signing key must come from the environment (<c>Jwt__SigningKey</c>), never from a file in the
/// repository; the app refuses to start without a valid one.
/// </summary>
public sealed class JwtOptions
{
    public const string Section = "Jwt";

    [Required]
    public string Issuer { get; init; } = "superx-api";

    [Required]
    public string Audience { get; init; } = "superx-web";

    /// <summary>Secret for HMAC-SHA256: at least 32 characters.</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 24 * 60)]
    public int LifetimeMinutes { get; init; } = 60;

    public SymmetricSecurityKey Key() => new(Encoding.UTF8.GetBytes(SigningKey));
}
