namespace SuperX.Application.Abstractions;

/// <summary>Turns passwords into slow, salted hashes and checks them. Passwords are never stored.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>
    /// Checks a password against a stored hash. With no hash (unknown email) it does the same
    /// amount of work and returns false, so the response time doesn't reveal which emails exist.
    /// </summary>
    bool Verify(string? hash, string password);
}
