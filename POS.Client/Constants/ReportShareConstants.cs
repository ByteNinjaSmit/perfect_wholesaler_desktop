namespace POS.Client.Constants;

/// <summary>
/// "Send on WhatsApp" from the report screens: server report-type keys
/// (POST /reports/share reportType) and the shared endpoint paths.
/// </summary>
public static class ReportShareConstants
{
    public const string DayBook = "day_book";
    public const string Sales = "sales";
    public const string Profit = "profit";
    public const string Inventory = "inventory";
    public const string Purchase = "purchase";
    public const string SaleReturn = "sale_return";

    public const string SharePath = "reports/share";
    public const string RecipientsPath = "reports/share/recipients";

    /// <summary>Server scope values used when a report has no scope selector.</summary>
    public const string ScopeStore = "store";
    public const string ScopeCompany = "company";

    /// <summary>Server recipient kind for a super admin (shown as "Super Admin").</summary>
    public const string KindSuperAdmin = "super_admin";
    public const string KindStore = "store";
    public const string KindWarehouse = "warehouse";

    public const string DialogTitle = "Send on WhatsApp";
}
