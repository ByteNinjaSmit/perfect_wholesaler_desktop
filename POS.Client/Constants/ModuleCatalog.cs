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
        new(AppModules.OpeningStock,    "Opening Stock"),
        new(AppModules.StockReduction,  "Stock Reduction"),
        new(AppModules.Pricing,         "Pricing"),
        new(AppModules.Parties,         "Parties"),
        new(AppModules.Purchases,       "Purchases"),
        new(AppModules.Sales,           "Sales"),
        new(AppModules.FranchiseSales,  "Franchise Sales"),
        new(AppModules.WarehouseSales,  "Warehouse Sales"),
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

/// <summary>One print-template choice shown in Settings (stored id + user-facing label).</summary>
public sealed record PrintTemplateOption(string Value, string Label);

/// <summary>
/// Print template identifiers — must match server printSettings enum.
/// The paper layouts print on A4. Their stored ids keep the legacy "a5_" spelling because
/// the server enum and every saved business setting use them; <see cref="Normalize"/> also
/// accepts "a4_" ids so a future server rename keeps working.
/// </summary>
public static class PrintTemplates
{
    public const string Thermal80mm = "thermal_80mm";
    /// <summary>A4 portrait bill (legacy stored id "a5_portrait").</summary>
    public const string A4Portrait  = "a5_portrait";
    /// <summary>KOT template, printed on the A4 layout (legacy stored id "a5_kot").</summary>
    public const string A4Kot       = "a5_kot";

    // Accepted on read only; never sent to the server (its enum does not list them).
    private const string A4PortraitAlias = "a4_portrait";
    private const string A4KotAlias      = "a4_kot";
    private const string A4ShortAlias    = "a4";
    private const string A5ShortAlias    = "a5";

    public static readonly IReadOnlyList<string> All = new List<string>
    {
        Thermal80mm, A4Portrait, A4Kot,
    };

    /// <summary>Settings dropdown entries (value = stored id, label = what the user sees).</summary>
    public static readonly IReadOnlyList<PrintTemplateOption> Options = new List<PrintTemplateOption>
    {
        new(Thermal80mm, "Thermal 80 mm"),
        new(A4Portrait,  "A4 Portrait"),
        new(A4Kot,       "A4 KOT"),
    };

    /// <summary>
    /// Maps a stored template id onto a known one: legacy "a5_*" and future "a4_*" ids both
    /// resolve to the A4 layouts. Returns null for an unknown or empty id.
    /// </summary>
    public static string? Normalize(string? id) => id?.Trim().ToLowerInvariant() switch
    {
        Thermal80mm                                                  => Thermal80mm,
        A4Portrait or A4PortraitAlias or A4ShortAlias or A5ShortAlias => A4Portrait,
        A4Kot or A4KotAlias                                          => A4Kot,
        _                                                            => null,
    };
}
