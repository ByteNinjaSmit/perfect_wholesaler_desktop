namespace POS.Client.Constants;

/// <summary>One selectable module row in the role permission editor.</summary>
public sealed record ModuleInfo(string Key, string Label);

/// <summary>
/// Catalog of all RBAC modules (key must match the server Module enum) with
/// human-friendly labels, plus print-template options. Centralised so the role
/// editor and any future settings UI share a single source of truth.
/// </summary>
public static class ModuleCatalog
{
    public static readonly IReadOnlyList<ModuleInfo> All = new List<ModuleInfo>
    {
        new(AppModules.Users,           "Users"),
        new(AppModules.Roles,           "Roles & Permissions"),
        new(AppModules.Business,        "Business Settings"),
        new(AppModules.Warehouse,       "Warehouse"),
        new(AppModules.Stores,          "Stores"),
        new(AppModules.Products,        "Products"),
        new(AppModules.Inventory,       "Inventory"),
        new(AppModules.Pricing,         "Pricing"),
        new(AppModules.Parties,         "Parties"),
        new(AppModules.Purchases,       "Purchases"),
        new(AppModules.Sales,           "Sales"),
        new(AppModules.FranchiseSales,  "Franchise Sales"),
        new(AppModules.Transfers,       "Transfers"),
        new(AppModules.Returns,         "Returns"),
        new(AppModules.Expenses,        "Expenses"),
        new(AppModules.Payments,        "Payments"),
        new(AppModules.CashSessions,    "Cash Sessions"),
        new(AppModules.CashAdvances,    "Cash Advances"),
        new(AppModules.CashExchanges,   "Cash Exchanges"),
        new(AppModules.CashBank,        "Cash & Bank"),
        new(AppModules.Staff,           "Staff"),
        new(AppModules.StaffAttendance, "Staff Attendance"),
        new(AppModules.StaffSalary,     "Staff Salary"),
        new(AppModules.StaffIncentive,  "Staff Incentive"),
        new(AppModules.DeadStock,       "Dead Stock"),
        new(AppModules.OtherIncome,     "Other Income"),
        new(AppModules.InventoryLoss,   "Inventory Loss"),
        new(AppModules.StockAudit,      "Stock Audit"),
        new(AppModules.BranchRequests,  "Branch Requests"),
        new(AppModules.AuditLogs,       "Audit Log"),
        new(AppModules.GstReports,      "GST Returns"),
    };
}

/// <summary>Print template identifiers — must match server printSettings enum.</summary>
public static class PrintTemplates
{
    public const string Thermal80mm = "thermal_80mm";
    public const string A5Portrait  = "a5_portrait";
    public const string A5Kot       = "a5_kot";

    public static readonly IReadOnlyList<string> All = new List<string>
    {
        Thermal80mm, A5Portrait, A5Kot,
    };
}
