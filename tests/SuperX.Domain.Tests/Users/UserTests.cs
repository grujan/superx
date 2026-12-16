using SuperX.Domain.Common;
using SuperX.Domain.Users;

namespace SuperX.Domain.Tests.Users;

public class UserTests
{
    private static readonly EmailAddress Email = new("someone@example.com");

    [Fact]
    public void A_customer_shops_for_a_client()
    {
        var clientId = Guid.NewGuid();

        var user = User.Customer(Email, "Ana", "hash", clientId);

        Assert.Equal(UserRole.Customer, user.Role);
        Assert.Equal(clientId, user.ClientId);
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Staff_cannot_be_created_with_the_customer_role()
    {
        var error = Assert.Throws<DomainException>(() => User.Staff(Email, "Ana", "hash", UserRole.Customer));

        Assert.Equal("user.invalid_role", error.Code);
    }

    [Fact]
    public void Staff_have_no_client()
    {
        var user = User.Staff(Email, "Sam", "hash", UserRole.Warehouse);

        Assert.Null(user.ClientId);
    }

    [Fact]
    public void A_deactivated_user_can_be_activated_again()
    {
        var user = User.Staff(Email, "Sam", "hash", UserRole.Sales);

        user.Deactivate();
        Assert.False(user.IsActive);

        user.Activate();
        Assert.True(user.IsActive);
    }
}
