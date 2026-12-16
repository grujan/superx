using SuperX.Domain.Common;

namespace SuperX.Domain.Users;

public enum UserRole
{
    /// <summary>Shops for one client: their cart, orders and invoices.</summary>
    Customer = 1,

    /// <summary>Back office: confirms and cancels orders, manages clients and invoices.</summary>
    Sales = 2,

    /// <summary>Back office: ships orders and books stock.</summary>
    Warehouse = 3,

    /// <summary>Everything, including the catalog and user accounts.</summary>
    Admin = 4,
}

/// <summary>
/// Someone who can sign in. A customer always acts for one client; staff work in the back
/// office. The domain only stores the password hash: hashing is the application's job.
/// </summary>
public sealed class User : AggregateRoot
{
    private User()
    {
        Name = string.Empty;
        Email = null!;
        PasswordHash = string.Empty;
    }

    private User(EmailAddress email, string name, string passwordHash, UserRole role, Guid? clientId)
    {
        Email = email ?? throw new ArgumentNullException(nameof(email));
        Name = Ensure.NotEmpty(name, "Name");
        PasswordHash = Ensure.NotEmpty(passwordHash, "Password hash", 500);
        Role = role;
        ClientId = clientId;
        IsActive = true;
    }

    public EmailAddress Email { get; private set; }
    public string Name { get; private set; }
    public string PasswordHash { get; private set; }
    public UserRole Role { get; private set; }

    /// <summary>The client a customer shops for. Staff have none.</summary>
    public Guid? ClientId { get; private set; }

    /// <summary>An inactive user cannot sign in.</summary>
    public bool IsActive { get; private set; }

    public static User Customer(EmailAddress email, string name, string passwordHash, Guid clientId) =>
        new(email, name, passwordHash, UserRole.Customer, clientId);

    public static User Staff(EmailAddress email, string name, string passwordHash, UserRole role) =>
        role == UserRole.Customer
            ? throw new DomainException("user.invalid_role", "A customer account needs a client; create it for the client instead.")
            : new User(email, name, passwordHash, role, clientId: null);

    public void ChangePassword(string passwordHash) =>
        PasswordHash = Ensure.NotEmpty(passwordHash, "Password hash", 500);

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
