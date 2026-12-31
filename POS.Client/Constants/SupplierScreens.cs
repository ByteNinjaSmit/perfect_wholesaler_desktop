using POS.Client.Services.Interfaces;

namespace POS.Client.Constants;

/// <summary>
/// Navigation keys of the screens that show supplier data. They are head-office only,
/// whatever modules the role grants (see <see cref="IPermissionService.CanSeeSuppliers"/>).
/// </summary>
public static class SupplierScreens
{
    private static readonly HashSet<string> NavKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Purchase", "PurchaseReturn",
        "Parties", "Users", "NewParty",
        "PurchaseReport", "ProductPurchaseReport",
        "GstReconciliation",
        "CashAdvances", // Party Advances
    };

    public static bool Contains(string navKey) => NavKeys.Contains(navKey);

    public static bool IsBlocked(string navKey, IPermissionService permissions) =>
        Contains(navKey) && !permissions.CanSeeSuppliers;
}
