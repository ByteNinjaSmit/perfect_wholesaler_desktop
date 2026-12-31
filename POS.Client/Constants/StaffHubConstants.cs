namespace POS.Client.Constants;

/// <summary>Tabs, navigation keys and filter values of the one Staff screen.</summary>
public static class StaffHub
{
    public const string NavKey = "Staff";

    public const string StaffTab = "staff";
    public const string AttendanceTab = "attendance";
    public const string SalaryTab = "salary";
    public const string MoneyTab = "money";

    // Store picker values: empty = every store, "null" = central (no store), else a store id.
    public const string AllStores = "";
    public const string CentralOnly = "null";

    public const string StatusActive = "active";
    public const string StatusLeft = "left";
    public const string StatusAll = "all";

    /// <summary>Panel "shown / hidden", remembered on this PC.</summary>
    public const string ScreenPreferencesFile = "staff-screen.json";

    /// <summary>Where each navigation key (the old screens' keys included) opens on the Staff screen.</summary>
    public static readonly IReadOnlyDictionary<string, (string Tab, bool Incentives)> Routes =
        new Dictionary<string, (string, bool)>
        {
            [NavKey] = (StaffTab, false),
            ["StaffList"] = (StaffTab, false),
            ["StaffSettlement"] = (StaffTab, false),
            ["StaffAttendance"] = (AttendanceTab, false),
            ["StaffSalary"] = (SalaryTab, false),
            ["StaffIncentive"] = (SalaryTab, true),
            ["StaffBonus"] = (MoneyTab, false),
        };
}
