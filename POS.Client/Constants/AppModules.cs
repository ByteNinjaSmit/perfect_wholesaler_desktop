namespace POS.Client.Constants;

/// <summary>
/// RBAC module identifiers. Values MUST match the server's
/// <c>Module</c> enum (src/shared/constants/modules.ts) so the desktop
/// can interpret the permission matrix returned by /auth/me/permissions.
/// </summary>
public static class AppModules
{
    public const string Auth            = "auth";
    public const string Users           = "users";
    public const string Roles           = "roles";
    public const string Business        = "business";
    public const string Warehouse       = "warehouse";
    public const string Stores          = "stores";
    public const string Products        = "products";
    public const string Inventory       = "inventory";
    public const string Pricing         = "pricing";
    public const string Parties         = "parties";
    public const string Purchases       = "purchases";
    public const string Sales           = "sales";
    public const string FranchiseSales   = "franchise_sales";
    public const string WarehouseSales   = "warehouse_sales";
    public const string Transfers       = "transfers";
    public const string Returns         = "returns";
    public const string Expenses        = "expenses";
    public const string Payments        = "payments";
    public const string CashSessions    = "cash_sessions";
    public const string CashAdvances    = "cash_advances";
    public const string CashExchanges   = "cash_exchanges";
    public const string CashBank        = "cash_bank";
    public const string Staff           = "staff";
    public const string StaffAttendance = "staff_attendance";
    public const string StaffSalary     = "staff_salary";
    public const string StaffIncentive  = "staff_incentive";
    public const string DeadStock       = "dead_stock";
    public const string OtherIncome     = "other_income";
    public const string InventoryLoss   = "inventory_loss";
    public const string StockAudit      = "stock_audit";
    public const string BranchRequests  = "branch_requests";
    public const string AuditLogs       = "audit_logs";
    public const string GstReports      = "gst_reports";
    public const string OpeningStock    = "opening_stock";
    public const string StockReduction  = "stock_reduction";
}

/// <summary>CRUD actions checked against a module permission.</summary>
public enum PermissionAction
{
    Create,
    Read,
    Update,
    Delete,
    Export,
}

/// <summary>
/// Modules with a live server-side export registry entry
/// (src/modules/export/export-registry.ts). A module needs both this AND
/// the export permission flag before its Export button lights up — extend
/// this list as more registry entries are added.
/// </summary>
public static class ExportableModules
{
    public static readonly IReadOnlySet<string> Keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        AppModules.Sales,
        AppModules.Inventory,
    };

    public static bool IsSupported(string moduleKey) => Keys.Contains(moduleKey);
}

/// <summary>
/// Head-office-only modules: a store-scoped user is denied even when the role grants them.
/// The server rejects the same users on every endpoint of these modules.
/// </summary>
public static class CentralOnlyModules
{
    public static readonly IReadOnlySet<string> Keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        AppModules.OpeningStock,
        AppModules.StockReduction,
    };
}

/// <summary>Well-known role name(s) that bypass module permission checks.</summary>
public static class AppRoles
{
    public const string SuperAdmin = "super_admin";
}
