using Microsoft.AspNetCore.Identity;
using SuperX.Application.Abstractions;

namespace SuperX.Infrastructure.Security;

/// <summary>
/// ASP.NET Core Identity's password hasher on its own, without the rest of Identity: PBKDF2 with
/// HMAC-SHA512, 100,000 iterations and a random salt per password, stored as one string.
/// </summary>
internal sealed class IdentityPasswordHasher : IPasswordHasher
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object NoUser = new();

    // The hash of a random password, so checking a login for an unknown email costs the same
    // as checking a real one.
    private static readonly string DummyHash = Hasher.HashPassword(NoUser, Guid.NewGuid().ToString());

    public string Hash(string password) => Hasher.HashPassword(NoUser, password);

    public bool Verify(string? hash, string password)
    {
        var result = Hasher.VerifyHashedPassword(NoUser, hash ?? DummyHash, password);
        return hash is not null && result != PasswordVerificationResult.Failed;
    }
}
