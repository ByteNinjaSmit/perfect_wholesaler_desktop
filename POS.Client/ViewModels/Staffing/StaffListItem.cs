using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Staffing;

/// <summary>One person as the Staff table and the side panel show them.</summary>
public sealed class StaffListItem
{
    private const string Dash = "—";

    public StaffOverviewRow Row { get; }
    public Staff Staff => Row.Staff;
    public string Id => Staff.Id;
    public string Name => Staff.Name;
    public bool IsLeft => Staff.IsLeft;
    public string CodeRole { get; }
    public string StoreLine { get; }

    public string State { get; }
    public string StateLabel { get; }
    public string TimeLabel { get; }

    public string CycleDayLabel { get; }
    public string EarnedLabel { get; }
    public string NextSalaryLabel { get; }

    public string AdvanceLabel { get; }
    public string DueLabel { get; }
    public string DueNote { get; }

    public IReadOnlyList<StaffActionItem> Actions { get; }
    public IReadOnlyList<StaffActionItem> DailyActions => Actions.Where(a => a.IsDaily).ToList();
    public IReadOnlyList<StaffActionItem> OtherActions => Actions.Where(a => !a.IsDaily).ToList();
    public bool HasOtherActions => OtherActions.Count > 0;
    public StaffActionItem? NextStep { get; }
    public bool HasNextStep => NextStep != null;

    public StaffListItem(StaffOverviewRow row, StaffRights rights, bool showStore)
    {
        Row = row;
        CodeRole = Join(Staff.StaffCode, Staff.RoleLabel);
        StoreLine = showStore ? Staff.StoreRef?.Name ?? "Central" : string.Empty;

        State = IsLeft ? string.Empty : StaffActionRules.StateOf(row);
        StateLabel = IsLeft ? Staff.LeftLabel : State switch
        {
            AttendanceBoardRow.CheckedIn => "Present",
            AttendanceBoardRow.CheckedOut => "Checked out",
            AttendanceBoardRow.MarkedAbsent => "Absent",
            _ => "Not marked",
        };
        TimeLabel = Times(row.Today);

        var cycle = row.Cycle;
        CycleDayLabel = cycle == null ? Dash : $"{cycle.DayNumber} of {cycle.Days} days";
        EarnedLabel = cycle?.Earned is { } earned ? $"Earned {Inr(earned)}" : string.Empty;
        NextSalaryLabel = cycle?.DueDate is { Length: > 0 } due ? $"Salary on {StaffDates.Short(due)}" : string.Empty;

        AdvanceLabel = StaffActionRules.HasAdvance(row) ? Inr(row.Advance!.Value) : Dash;
        DueLabel = StaffActionRules.HasSalaryDue(row) && row.SalaryDue!.Amount is { } amount ? Inr(amount) : Dash;
        DueNote = !StaffActionRules.HasSalaryDue(row) ? string.Empty
            : Join(row.SalaryDue!.Cycles > 1 ? $"{row.SalaryDue.Cycles} cycles" : string.Empty,
                row.SalaryDue.IsEstimate ? "est." : string.Empty,
                row.SalaryDue.Amount == 0 ? "to settle" : string.Empty);

        Actions = StaffActionRules.For(row, rights);
        NextStep = StaffActionRules.NextStep(row, rights);
    }

    private static string Inr(decimal amount) => ExportFormatting.FormatInr(amount);

    private static string Join(params string?[] parts) =>
        string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string Times(StaffTodayState? today) => Join(
        today?.CheckInAt is { Length: > 0 } checkIn ? $"In {StaffDates.Time(checkIn)}" : null,
        today?.CheckOutAt is { Length: > 0 } checkOut ? $"Out {StaffDates.Time(checkOut)}" : null);
}
