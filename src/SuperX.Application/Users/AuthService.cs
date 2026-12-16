using Microsoft.Extensions.Logging;
using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Users;

namespace SuperX.Application.Users;

/// <summary>Signing in, and self-service registration for private customers.</summary>
public sealed partial class AuthService(
    IRepository<User> users,
    IRepository<Client> clients,
    IPasswordHasher passwords,
    IUnitOfWork unitOfWork,
    ILogger<AuthService> logger)
{
    /// <summary>
    /// Returns the user if the email and password match an active account, otherwise null. The
    /// caller is not told which part was wrong, so it cannot find out which emails have accounts.
    /// </summary>
    public async Task<UserDto?> SignInAsync(string email, string password, CancellationToken ct = default)
    {
        var user = TryParse(email) is { } address
            ? await users.FirstOrDefaultAsync(u => u.Email == address, ct)
            : null;

        var passwordMatches = passwords.Verify(user?.PasswordHash, password);
        if (user is null || !passwordMatches || !user.IsActive)
        {
            LogSignInFailed(email, user is null ? "unknown email" : passwordMatches ? "inactive" : "wrong password");
            return null;
        }

        LogSignedIn(user.Id, user.Role);
        return UserDto.From(user);
    }

    /// <summary>Creates a private client and its login in one go. Companies are set up by staff.</summary>
    public async Task<UserDto> RegisterCustomerAsync(RegisterCustomerRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var email = new EmailAddress(request.Email);
        if (await users.FirstOrDefaultAsync(u => u.Email == email, ct) is not null
            || await clients.FirstOrDefaultAsync(c => c.Email == email, ct) is not null)
        {
            throw new ConflictException($"An account with email {email} already exists.");
        }

        var client = Client.Individual(request.Name, email, request.Address.ToDomain());
        var user = User.Customer(email, request.Name, passwords.Hash(request.Password), client.Id);
        await clients.AddAsync(client, ct);
        await users.AddAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);

        LogRegistered(user.Id, client.Id);
        return UserDto.From(user);
    }

    /// <summary>Checked on every request, so a deactivated account loses access at once, not when its token expires.</summary>
    public async Task<bool> IsActiveAsync(Guid userId, CancellationToken ct = default) =>
        await users.GetByIdAsync(userId, ct) is { IsActive: true };

    public async Task<ProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetRequiredAsync(userId, ct);
        var client = user.ClientId is { } clientId ? await clients.GetByIdAsync(clientId, ct) : null;
        return new ProfileDto(UserDto.From(user), client is null ? null : ClientDto.From(client));
    }

    private static EmailAddress? TryParse(string email)
    {
        try
        {
            return new EmailAddress(email);
        }
        catch (DomainException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in failed for {Email}: {Reason}")]
    private partial void LogSignInFailed(string email, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} signed in as {Role}")]
    private partial void LogSignedIn(Guid userId, UserRole role);

    [LoggerMessage(Level = LogLevel.Information, Message = "Customer {UserId} registered for client {ClientId}")]
    private partial void LogRegistered(Guid userId, Guid clientId);
}
