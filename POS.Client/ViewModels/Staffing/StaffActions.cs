using POS.Client.Constants;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Staffing;

/// <summary>Everything that can be done to one person on the Staff screen.</summary>
public enum StaffAction
{
    MarkPresent,
    MarkAbsent,
    CheckOut,
    PaySalary,
    GiveAdvance,
    ReceiveBack,
    PayWithGoods,
    GiveBonus,
    SetIncentive,
    Edit,
    Deactivate,
    Reactivate,
    PrintLastSlip,
}

/// <summary>One action offered for one person (row button, "..." menu and side panel use the same list).</summary>
public sealed record StaffActionItem(StaffAction Action, string Label, string StaffId)
{
    /// <summary>The main money button.</summary>
    public bool IsPrimary => Action == StaffAction.PaySalary;

    /// <summary>Used every day: a button in the side panel. The others are behind its "More".</summary>
    public bool IsDaily => Action is StaffAction.MarkPresent or StaffAction.MarkAbsent or StaffAction.CheckOut
        or StaffAction.PaySalary or StaffAction.GiveAdvance or StaffAction.ReceiveBack or StaffAction.Reactivate;
}

/// <summary>The user's rights the Staff screen depends on.</summary>
public sealed record StaffRights(IPermissionService Permissions)
{
    public bool AddStaff => Permissions.CanCreate(AppModules.Staff);
    public bool EditStaff => Permissions.CanUpdate(AppModules.Staff);
    public bool MarkAttendance => Permissions.CanCreate(AppModules.StaffAttendance);
    public bool ChangeAttendance => Permissions.CanUpdate(AppModules.StaffAttendance);
    public bool ViewAttendance => Permissions.CanRead(AppModules.StaffAttendance);
    public bool ViewSalary => Permissions.CanRead(AppModules.StaffSalary);
    public bool GenerateSalary => Permissions.CanCreate(AppModules.StaffSalary);
    public bool PaySalary => Permissions.CanUpdate(AppModules.StaffSalary);
    public bool GiveAdvance => Permissions.CanCreate(AppModules.CashAdvances);
    public bool GiveBonus => Permissions.CanCreate(AppModules.StaffIncentive);
    public bool ViewIncentives => Permissions.CanRead(AppModules.StaffIncentive);
    public bool ViewMoney => ViewSalary || ViewIncentives || Permissions.CanRead(AppModules.CashAdvances);
}

/// <summary>Which actions a person's row offers, and which one is the next sensible step.</summary>
public static class StaffActionRules
{
    public static string Label(StaffAction action) => action switch
    {
        StaffAction.MarkPresent => "Mark Present",
        StaffAction.MarkAbsent => "Mark Absent",
        StaffAction.CheckOut => "Check Out",
        StaffAction.PaySalary => "Pay Salary",
        StaffAction.GiveAdvance => "Give Advance",
        StaffAction.ReceiveBack => "Receive Back",
        StaffAction.PayWithGoods => "Pay with Goods",
        StaffAction.GiveBonus => "Give Bonus",
        StaffAction.SetIncentive => "Set Incentive",
        StaffAction.Edit => "Edit",
        StaffAction.Deactivate => "Deactivate",
        StaffAction.Reactivate => "Reactivate",
        StaffAction.PrintLastSlip => "Print Last Slip",
        _ => action.ToString(),
    };

    public static string StateOf(StaffOverviewRow row) => row.Today?.State ?? AttendanceBoardRow.NotMarked;

    /// <summary>A cycle waits for payment or settlement (₹0 when only an advance / incentive is left).</summary>
    public static bool HasSalaryDue(StaffOverviewRow row) => row.SalaryDue?.Oldest != null;

    /// <summary>Money is owed: what the "Salary due" total and filter count.</summary>
    public static bool OwesSalary(StaffOverviewRow row) => row.SalaryDue?.Amount > 0;

    public static bool HasAdvance(StaffOverviewRow row) => row.Advance > 0;

    public static IReadOnlyList<StaffActionItem> For(StaffOverviewRow row, StaffRights rights) =>
        Allowed(row, rights).Select(a => Item(a, row)).ToList();

    /// <summary>Mark Present when not in today, else Pay Salary when due, else Check Out; null = nothing to do.</summary>
    public static StaffActionItem? NextStep(StaffOverviewRow row, StaffRights rights)
    {
        var allowed = Allowed(row, rights).ToHashSet();
        StaffAction? next =
            allowed.Contains(StaffAction.MarkPresent) ? StaffAction.MarkPresent
            : allowed.Contains(StaffAction.PaySalary) && HasSalaryDue(row) ? StaffAction.PaySalary
            : allowed.Contains(StaffAction.CheckOut) ? StaffAction.CheckOut
            : null;
        return next is { } action ? Item(action, row) : null;
    }

    private static StaffActionItem Item(StaffAction action, StaffOverviewRow row) =>
        new(action, Label(action), row.Staff.Id);

    private static IEnumerable<StaffAction> Allowed(StaffOverviewRow row, StaffRights rights)
    {
        var active = row.Staff.IsActive;
        var state = StateOf(row);
        var isIn = state is AttendanceBoardRow.CheckedIn or AttendanceBoardRow.CheckedOut;

        if (active && !isIn && rights.MarkAttendance) yield return StaffAction.MarkPresent;
        // Turning a check-in into "absent" clears its times: it needs the update right too.
        if (active && state == AttendanceBoardRow.NotMarked && rights.MarkAttendance) yield return StaffAction.MarkAbsent;
        if (active && isIn && rights.MarkAttendance && rights.ChangeAttendance) yield return StaffAction.MarkAbsent;
        if (active && state == AttendanceBoardRow.CheckedIn && rights.ChangeAttendance) yield return StaffAction.CheckOut;

        if (rights.PaySalary && (active || HasSalaryDue(row))) yield return StaffAction.PaySalary;
        if (active && rights.GiveAdvance) yield return StaffAction.GiveAdvance;
        if (rights.PaySalary && HasAdvance(row)) yield return StaffAction.ReceiveBack;
        if (rights.PaySalary && (active || HasSalaryDue(row))) yield return StaffAction.PayWithGoods;
        if (active && rights.GiveBonus) yield return StaffAction.GiveBonus;
        if (active && rights.GiveBonus) yield return StaffAction.SetIncentive;
        if (rights.EditStaff) yield return StaffAction.Edit;
        if (rights.EditStaff) yield return active ? StaffAction.Deactivate : StaffAction.Reactivate;
        if (rights.ViewSalary) yield return StaffAction.PrintLastSlip;
    }
}
