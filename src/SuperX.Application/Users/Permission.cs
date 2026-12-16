namespace SuperX.Application.Users;

/// <summary>
/// What a signed-in user may do. Endpoints ask for a permission, never for a role, so a role can
/// change what it may do in one place: <see cref="RolePermissions"/>.
/// </summary>
public static class Permission
{
    public const string ManageCatalog = "catalog.manage";
    public const string ManageClients = "clients.manage";
    public const string ViewOrders = "orders.view";

    /// <summary>Confirm (and invoice) or cancel an order.</summary>
    public const string ProcessOrders = "orders.process";

    public const string ShipOrders = "orders.ship";
    public const string ManageStock = "stock.manage";
    public const string ManageBilling = "billing.manage";
    public const string ManageUsers = "users.manage";

    public static IReadOnlyList<string> All { get; } =
    [
        ManageCatalog,
        ManageClients,
        ViewOrders,
        ProcessOrders,
        ShipOrders,
        ManageStock,
        ManageBilling,
        ManageUsers,
    ];
}
