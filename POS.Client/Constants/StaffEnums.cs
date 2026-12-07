using System.Collections.Generic;
using System.Linq;

namespace POS.Client.Constants;

/// <summary>
/// Centralised staff-domain enums + display labels. Values MUST match the server
/// (modules/staff/*, cash-advances/*). UI binds to the <c>*Options</c> lists so
/// no enum strings are hardcoded in views/viewmodels.
/// </summary>
public static class StaffEnums
{
    // ── Option item used by ComboBoxes (value + label) ──────────────
    public sealed class Option
    {
        public string Value { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private static Option Opt(string value, string label) => new() { Value = value, Label = label };

    // ── Staff role ──────────────────────────────────────────────────
    public static readonly IReadOnlyList<Option> RoleOptions = new[]
    {
        Opt("store_admin", "Store Admin"),
        Opt("salesman", "Salesman"),
        Opt("stock_manager", "Stock Manager"),
        Opt("cashier", "Cashier"),
        Opt("partner", "Partner"),
        Opt("warehouse_staff", "Warehouse Staff"),
        Opt("helper", "Helper"),
        Opt("manager", "Manager"),
        Opt("other", "Other"),
    };

    public static readonly IReadOnlyList<Option> StatusOptions = new[]
    {
        Opt("active", "Active"),
        Opt("inactive", "Inactive"),
        Opt("terminated", "Terminated"),
    };

    public static readonly IReadOnlyList<Option> SalaryFrequencyOptions = new[]
    {
        Opt("monthly", "Monthly"),
        Opt("weekly", "Weekly"),
        Opt("daily", "Daily"),
    };

    public static readonly IReadOnlyList<Option> AttendanceStatusOptions = new[]
    {
        Opt("present", "Present"),
        Opt("absent", "Absent"),
    };

    // ── Staff status values ─────────────────────────────────────────
    public const string StaffActive = "active";
    /// <summary>Shown for every non-active status (inactive / terminated).</summary>
    public const string LeftLabel = "Left";

    // ── Salary state (computed by the server, shown on the payroll board) ──
    public const string StateNotGenerated = "not_generated";
    public const string StatePending = "pending";
    public const string StatePartial = "partial";
    public const string StatePaid = "paid";
    public const string StateNothingDue = "nothing_due";
    public const string StateCancelled = "cancelled";

    public static readonly IReadOnlyList<Option> SalaryStateOptions = new[]
    {
        Opt(StateNotGenerated, "Not generated"),
        Opt(StatePending, "Pending"),
        Opt(StatePartial, "Partially paid"),
        Opt(StatePaid, "Paid"),
        Opt(StateNothingDue, "Nothing to pay"),
    };

    public static readonly IReadOnlyList<Option> SalaryStatusOptions = new[]
    {
        Opt("pending", "Pending"),
        Opt("partially_paid", "Partially Paid"),
        Opt("paid", "Paid"),
        Opt("draft", "Draft"),
        Opt("cancelled", "Cancelled"),
    };

    public static readonly IReadOnlyList<Option> PayModeOptions = new[]
    {
        Opt("cash", "Cash"),
        Opt("upi", "UPI"),
        Opt("bank", "Bank Transfer"),
        Opt("card", "Card"),
        Opt("cheque", "Cheque"),
        Opt("online", "Online"),
        Opt("other", "Other"),
    };

    public static readonly IReadOnlyList<Option> AdvanceStatusOptions = new[]
    {
        Opt("open", "Open"),
        Opt("partial", "Partial"),
        Opt("settled", "Settled"),
        Opt("cancelled", "Cancelled"),
    };

    public static readonly IReadOnlyList<Option> CounterpartyTypeOptions = new[]
    {
        Opt("staff", "Staff"),
        Opt("party", "Party"),
    };

    // ── Label resolvers (grid display) ──────────────────────────────
    public static string RoleLabel(string value) => Label(RoleOptions, value);
    public static string StatusLabel(string value) => value is "inactive" or "terminated" ? LeftLabel : Label(StatusOptions, value);
    public static string AttendanceLabel(string value) => Label(AttendanceStatusOptions, value);
    public static string SalaryStatusLabel(string value) => Label(SalaryStatusOptions, value);
    /// <summary>Label of a salary state; falls back to the stored status values (cancelled, partially_paid...).</summary>
    public static string SalaryStateLabel(string value) =>
        SalaryStateOptions.FirstOrDefault(o => o.Value == value)?.Label ?? SalaryStatusLabel(value);
    public static string PayModeLabel(string value) => Label(PayModeOptions, value);
    public static string AdvanceStatusLabel(string value) => Label(AdvanceStatusOptions, value);

    private static string Label(IReadOnlyList<Option> opts, string value) =>
        opts.FirstOrDefault(o => o.Value == value)?.Label ?? value;
}
