using System.Security.Claims;
using SuperX.Application.Users;
using SuperX.Domain.Users;

namespace SuperX.Api.Security;

public static class ClaimsPrincipalExtensions
{
    public static Guid UserId(this ClaimsPrincipal user) => RequiredGuid(user, SuperXClaims.UserId);

    /// <summary>The client a customer shops for. Only call it behind the customer policy.</summary>
    public static Guid ClientId(this ClaimsPrincipal user) => RequiredGuid(user, SuperXClaims.ClientId);

    public static bool HasPermission(this ClaimsPrincipal user, string permission) =>
        Enum.TryParse<UserRole>(user.FindFirstValue(SuperXClaims.Role), out var role)
        && RolePermissions.Of(role).Contains(permission);

    private static Guid RequiredGuid(ClaimsPrincipal user, string claim) =>
        Guid.TryParse(user.FindFirstValue(claim), out var value)
            ? value
            : throw new InvalidOperationException($"The access token has no valid '{claim}' claim.");
}
