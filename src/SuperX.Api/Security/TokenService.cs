using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SuperX.Application.Contracts;

namespace SuperX.Api.Security;

/// <summary>What a successful sign-in returns. The web app sends the token as <c>Authorization: Bearer …</c>.</summary>
public sealed record SignInResponse(string AccessToken, DateTimeOffset ExpiresAt, UserDto User);

/// <summary>Issues signed JWT access tokens.</summary>
public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider time)
{
    public SignInResponse Issue(UserDto user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var jwt = options.Value;
        var now = time.GetUtcNow();
        var expiresAt = now.AddMinutes(jwt.LifetimeMinutes);

        // Permissions are not in the token: the API looks them up from the role on every request,
        // so a change to what a role may do applies at once.
        var claims = new Dictionary<string, object>
        {
            [SuperXClaims.UserId] = user.Id.ToString(),
            [SuperXClaims.Email] = user.Email,
            [SuperXClaims.Name] = user.Name,
            [SuperXClaims.Role] = user.Role.ToString(),
        };
        if (user.ClientId is { } clientId)
        {
            claims[SuperXClaims.ClientId] = clientId.ToString();
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(jwt.Key(), SecurityAlgorithms.HmacSha256),
        });

        return new SignInResponse(token, expiresAt, user);
    }
}
