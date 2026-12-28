using POS.Client.Services.Interfaces;

namespace POS.Client.Constants;

/// <summary>Navigation keys only the super admin may open, whatever modules a role grants.</summary>
public static class SuperAdminScreens
{
    private static readonly HashSet<string> NavKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "BusinessSettings", "Warehouse", "Stores",
        "UserManagement", "Roles", "FinancialYears",
        DeviceMonitorConstants.NavKey,
    };

    public static bool Contains(string navKey) => NavKeys.Contains(navKey);

    public static bool IsBlocked(string navKey, IPermissionService permissions) =>
        Contains(navKey) && !permissions.IsSuperAdmin;
}
