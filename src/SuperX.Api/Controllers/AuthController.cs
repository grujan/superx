using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SuperX.Api.Security;
using SuperX.Application.Contracts;
using SuperX.Application.Users;

namespace SuperX.Api.Controllers;

/// <summary>Signing in and registering. Open to everyone, but rate limited per IP address.</summary>
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting(SecuritySetup.AuthRateLimit)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
public sealed class AuthController(AuthService auth, TokenService tokens) : ApiController
{
    /// <summary>
    /// Exchanges email and password for an access token. A wrong email and a wrong password give
    /// the same answer, so nobody can find out which emails have accounts.
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SignInResponse>> Login(SignInRequest request, CancellationToken ct)
    {
        var user = await auth.SignInAsync(request.Email, request.Password, ct);
        if (user is null)
        {
            var problem = ProblemDetailsFactory.CreateProblemDetails(
                HttpContext,
                StatusCodes.Status401Unauthorized,
                title: "Sign-in failed",
                detail: "The email or password is wrong, or the account is disabled.");
            problem.Extensions["code"] = "auth.invalid_credentials";
            return new ObjectResult(problem) { StatusCode = StatusCodes.Status401Unauthorized };
        }

        return tokens.Issue(user);
    }

    /// <summary>Opens an account for a private customer (paying by card) and signs them in.</summary>
    [HttpPost("register")]
    [ProducesResponseType<SignInResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterCustomerRequest request, CancellationToken ct)
    {
        var user = await auth.RegisterCustomerAsync(request, ct);
        return Created("/api/me", tokens.Issue(user));
    }
}
