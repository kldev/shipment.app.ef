namespace Shipment.Web.Components.Layout;

/// <summary>A menu entry.</summary>
public sealed record NavItem(string Icon, string Path, string Label);

/// <summary>A group of the menu; Label null = no heading.</summary>
public sealed record NavGroup(string? Label, IReadOnlyList<NavItem> Items);

/// <summary>
/// The menu: one group per area of the business, one entry per bounded context (docs/domain.md). Everyone is an admin
/// for now (ADR 0006), so nothing is hidden by role.
/// </summary>
public static class NavItems
{
    public static readonly IReadOnlyList<NavGroup> Groups =
    [
        new(null, [new("layout-dashboard", "dashboard", "Dashboard")]),
        new(
            "Operations",
            [
                new("shopping-cart", "orders", "Orders"),
                new("package-check", "picking", "Picking"),
                new("package", "shipments", "Shipments"),
                new("map", "tracking", "Live tracking"),
                new("bike", "couriers", "Couriers"),
            ]
        ),
        new(
            "Network",
            [new("store", "partners", "Partners"), new("users", "customers", "Customers")]
        ),
        new(
            "Control",
            [new("shield-check", "compliance", "Compliance"), new("receipt", "billing", "Billing")]
        ),
        new("Admin", [new("user-round", "users", "Users")]),
    ];
}
