using SuperX.Domain.Users;

namespace SuperX.Application.Users;

/// <summary>Which role may do what. Customers have no back-office permissions at all.</summary>
public static class RolePermissions
{
    private static readonly Dictionary<UserRole, IReadOnlyList<string>> Granted = new()
    {
        [UserRole.Customer] = [],
        [UserRole.Sales] =
        [
            Permission.ManageClients,
            Permission.ViewOrders,
            Permission.ProcessOrders,
            Permission.ManageBilling,
        ],
        [UserRole.Warehouse] =
        [
            Permission.ViewOrders,
            Permission.ShipOrders,
            Permission.ManageStock,
        ],
        [UserRole.Admin] = Permission.All,
    };

    public static IReadOnlyList<string> Of(UserRole role) => Granted[role];

    public static IReadOnlyList<UserRole> With(string permission) =>
        [.. Granted.Where(entry => entry.Value.Contains(permission)).Select(entry => entry.Key)];
}
