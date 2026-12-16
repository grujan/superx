using Microsoft.Extensions.Logging;
using SuperX.Application.Abstractions;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Users;

namespace SuperX.Application.Users;

/// <summary>User accounts, managed by an admin: staff, and logins for company clients.</summary>
public sealed partial class UserService(
    IRepository<User> users,
    IRepository<Client> clients,
    IPasswordHasher passwords,
    IUnitOfWork unitOfWork,
    ILogger<UserService> logger)
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken ct = default) =>
        [.. (await users.ListAsync(ct: ct)).OrderBy(u => u.Role).ThenBy(u => u.Name).Select(UserDto.From)];

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var email = new EmailAddress(request.Email);
        if (await users.FirstOrDefaultAsync(u => u.Email == email, ct) is not null)
        {
            throw new ConflictException($"A user with email {email} already exists.");
        }

        var hash = passwords.Hash(request.Password);
        User user;
        if (request.Role == UserRole.Customer)
        {
            var clientId = request.ClientId
                ?? throw new DomainException("user.client_required", "A customer account needs a client.");
            await clients.GetRequiredAsync(clientId, ct);
            user = User.Customer(email, request.Name, hash, clientId);
        }
        else
        {
            user = User.Staff(email, request.Name, hash, request.Role);
        }

        await users.AddAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);

        LogCreated(user.Id, user.Role);
        return UserDto.From(user);
    }

    /// <summary>Activates or deactivates an account. Admins cannot lock themselves out.</summary>
    public async Task<UserDto> SetActiveAsync(Guid userId, bool active, Guid currentUserId, CancellationToken ct = default)
    {
        if (!active && userId == currentUserId)
        {
            throw new DomainException("user.cannot_deactivate_self", "You cannot deactivate your own account.");
        }

        var user = await users.GetRequiredAsync(userId, ct);
        if (active)
        {
            user.Activate();
        }
        else
        {
            user.Deactivate();
        }

        await unitOfWork.SaveChangesAsync(ct);
        LogActiveChanged(user.Id, active, currentUserId);
        return UserDto.From(user);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} created with role {Role}")]
    private partial void LogCreated(Guid userId, UserRole role);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} active set to {Active} by {ChangedBy}")]
    private partial void LogActiveChanged(Guid userId, bool active, Guid changedBy);
}
