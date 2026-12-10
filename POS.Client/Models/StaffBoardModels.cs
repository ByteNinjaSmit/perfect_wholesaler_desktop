using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ─────────────────────────────────────────────────────────────────────────────
// Read models of the attendance "today" board, the salary cycle and the monthly
// payroll board (GET staff/attendance/today, GET staff/salary/board).
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>One 30-day salary cycle of a staff member. Day fields are yyyy-MM-dd.</summary>
public class SalaryCycle
{
    public const int DefaultDays = 30;

    [JsonPropertyName("periodStart")] public string? PeriodStart { get; set; }
    [JsonPropertyName("periodEnd")] public string? PeriodEnd { get; set; }
    /// <summary>Period end, cut short at the leaving date.</summary>
    [JsonPropertyName("effectiveEnd")] public string? EffectiveEnd { get; set; }
    [JsonPropertyName("dueDate")] public string? DueDate { get; set; }
    [JsonPropertyName("isComplete")] public bool IsComplete { get; set; }
    [JsonPropertyName("isFinal")] public bool IsFinal { get; set; }
    [JsonPropertyName("dayNumber")] public int DayNumber { get; set; }
    [JsonPropertyName("cycleDays")] public int CycleDays { get; set; } = DefaultDays;

    [JsonIgnore] private string? LastDay => EffectiveEnd ?? PeriodEnd;

    [JsonIgnore] public string RangeLabel => StaffDates.ShortRange(PeriodStart, LastDay);

    [JsonIgnore]
    public string Label
    {
        get
        {
            var text = $"{StaffDates.Long(PeriodStart)} – {StaffDates.Long(LastDay)} · due {StaffDates.Long(DueDate)}";
            if (!IsComplete) text += $" · day {DayNumber} of {CycleDays}";
            if (IsFinal) text += " · final";
            return text;
        }
    }
}

// ── Attendance today board ──────────────────────────────────────────
public class AttendanceTodayBoard
{
    [JsonPropertyName("date")] public string? Date { get; set; }
    [JsonPropertyName("counts")] public AttendanceBoardCounts Counts { get; set; } = new();
    [JsonPropertyName("rows")] public List<AttendanceBoardRow> Rows { get; set; } = new();
}

public class AttendanceBoardCounts
{
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("notMarked")] public int NotMarked { get; set; }
    [JsonPropertyName("absent")] public int Absent { get; set; }
    [JsonPropertyName("checkedIn")] public int CheckedIn { get; set; }
    [JsonPropertyName("checkedOut")] public int CheckedOut { get; set; }
}

public class AttendanceBoardStaff
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("staffCode")] public string StaffCode { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("storeName")] public string? StoreName { get; set; }

    [JsonIgnore]
    public string Subtitle => string.Join("  ·  ",
        new[] { StaffCode, StaffEnums.RoleLabel(Role), StoreName }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

public class AttendanceBoardEntry
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("checkInAt")] public string? CheckInAt { get; set; }
    [JsonPropertyName("checkOutAt")] public string? CheckOutAt { get; set; }
    [JsonPropertyName("workedMinutes")] public int WorkedMinutes { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
}

/// <summary>One staff member on today's board. Observable so a mark updates the row in place.</summary>
public partial class AttendanceBoardRow : ObservableObject
{
    public const string NotMarked = "not_marked";
    public const string MarkedAbsent = "absent";
    public const string CheckedIn = "checked_in";
    public const string CheckedOut = "checked_out";

    [JsonPropertyName("staff")] public AttendanceBoardStaff Staff { get; set; } = new();

    [ObservableProperty]
    [property: JsonPropertyName("state")]
    [NotifyPropertyChangedFor(nameof(IsAbsent), nameof(IsCheckedOut), nameof(CanCheckOut), nameof(IsInList))]
    private string _state = NotMarked;

    [ObservableProperty]
    [property: JsonPropertyName("attendance")]
    [NotifyPropertyChangedFor(nameof(InLabel), nameof(OutLabel))]
    private AttendanceBoardEntry? _attendance;

    /// <summary>A request for this row is running: its buttons are disabled.</summary>
    [ObservableProperty]
    [property: JsonIgnore]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    [JsonIgnore] public bool IsIdle => !IsBusy;
    [JsonIgnore] public bool IsAbsent => State == MarkedAbsent;
    [JsonIgnore] public bool IsCheckedOut => State == CheckedOut;
    [JsonIgnore] public bool CanCheckOut => State == CheckedIn;
    /// <summary>Belongs to the "checked in" column (otherwise "not checked in").</summary>
    [JsonIgnore] public bool IsInList => State is CheckedIn or CheckedOut;
    [JsonIgnore] public string InLabel => StaffDates.Time(Attendance?.CheckInAt);
    [JsonIgnore] public string OutLabel => StaffDates.Time(Attendance?.CheckOutAt);

    /// <summary>Takes over the record the server returned after a mark / check-out.</summary>
    public void Apply(StaffAttendance record)
    {
        Attendance = new AttendanceBoardEntry
        {
            Id = record.Id,
            Status = AttendanceDayCodes.Normalize(record.Status),
            CheckInAt = record.CheckInAt,
            CheckOutAt = record.CheckOutAt,
            WorkedMinutes = record.WorkedMinutes,
            Notes = record.Notes,
        };
        State = StateFor(record.Status, record.CheckOutAt);
    }

    public static string StateFor(string status, string? checkOutAt) =>
        AttendanceDayCodes.Normalize(status) == AttendanceDayCodes.Absent ? MarkedAbsent
        : string.IsNullOrEmpty(checkOutAt) ? CheckedIn
        : CheckedOut;
}

// ── Payroll board ───────────────────────────────────────────────────
public class SalaryBoard
{
    [JsonPropertyName("month")] public string? Month { get; set; }
    [JsonPropertyName("today")] public string? Today { get; set; }
    [JsonPropertyName("isCurrentMonth")] public bool IsCurrentMonth { get; set; }
    [JsonPropertyName("stats")] public SalaryBoardStats Stats { get; set; } = new();
    [JsonPropertyName("olderOutstanding")] public SalaryOlderOutstanding? OlderOutstanding { get; set; }
    [JsonPropertyName("rows")] public List<SalaryBoardRow> Rows { get; set; } = new();
    [JsonPropertyName("running")] public List<SalaryRunningRow> Running { get; set; } = new();
}

public class SalaryBoardStats
{
    [JsonPropertyName("staffCount")] public int StaffCount { get; set; }
    [JsonPropertyName("totalPayable")] public decimal TotalPayable { get; set; }
    [JsonPropertyName("paid")] public decimal Paid { get; set; }
    [JsonPropertyName("remaining")] public decimal Remaining { get; set; }
    [JsonPropertyName("estimatedNotGenerated")] public decimal EstimatedNotGenerated { get; set; }
    [JsonPropertyName("counts")] public SalaryBoardCounts Counts { get; set; } = new();

    [JsonIgnore] public bool HasEstimate => EstimatedNotGenerated > 0;
}

public class SalaryBoardCounts
{
    [JsonPropertyName("paid")] public int Paid { get; set; }
    [JsonPropertyName("partial")] public int Partial { get; set; }
    [JsonPropertyName("pending")] public int Pending { get; set; }
    [JsonPropertyName("notGenerated")] public int NotGenerated { get; set; }
    [JsonPropertyName("nothingDue")] public int NothingDue { get; set; }
}

public class SalaryOlderOutstanding
{
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("oldestMonth")] public string? OldestMonth { get; set; }
}

public class SalaryBoardStaff
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("staffCode")] public string StaffCode { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public string? StoreId { get; set; }
    [JsonPropertyName("storeName")] public string? StoreName { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = StaffEnums.StaffActive;
    [JsonPropertyName("exitDate")] public string? ExitDate { get; set; }
    [JsonPropertyName("payBasis")] public string? PayBasis { get; set; }
    [JsonPropertyName("salaryAmount")] public decimal SalaryAmount { get; set; }
    [JsonPropertyName("dailyRate")] public decimal DailyRate { get; set; }

    [JsonIgnore] public bool IsLeft => Status != StaffEnums.StaffActive;
    [JsonIgnore]
    public string Subtitle => string.Join("  ·  ",
        new[] { StaffCode, StoreName }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

/// <summary>Business-state permissions of a row; the screen combines them with the user's rights.</summary>
public class SalaryBoardPolicy
{
    [JsonPropertyName("canGenerate")] public bool CanGenerate { get; set; }
    [JsonPropertyName("canRegenerate")] public bool CanRegenerate { get; set; }
    [JsonPropertyName("canPay")] public bool CanPay { get; set; }
    [JsonPropertyName("canCancel")] public bool CanCancel { get; set; }
    [JsonPropertyName("canPrint")] public bool CanPrint { get; set; }
    [JsonPropertyName("canLock")] public bool CanLock { get; set; }
}

public partial class SalaryBoardRow : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    [JsonPropertyName("rowKey")] public string RowKey { get; set; } = string.Empty;
    [JsonPropertyName("staff")] public SalaryBoardStaff Staff { get; set; } = new();
    [JsonPropertyName("periodStart")] public string? PeriodStart { get; set; }
    [JsonPropertyName("periodEnd")] public string? PeriodEnd { get; set; }
    [JsonPropertyName("dueDate")] public string? DueDate { get; set; }
    [JsonPropertyName("isFinal")] public bool IsFinal { get; set; }
    [JsonPropertyName("presentDays")] public int PresentDays { get; set; }
    [JsonPropertyName("absentDays")] public int AbsentDays { get; set; }
    [JsonPropertyName("payableDays")] public int PayableDays { get; set; }
    [JsonPropertyName("perDayRate")] public decimal PerDayRate { get; set; }
    // Money breakdown of the cycle; null when the server does not send it.
    [JsonPropertyName("earned")] public decimal? Earned { get; set; }
    [JsonPropertyName("additions")] public decimal? Additions { get; set; }
    [JsonPropertyName("deductions")] public decimal? Deductions { get; set; }
    [JsonPropertyName("state")] public string State { get; set; } = StaffEnums.StatePending;
    [JsonPropertyName("salaryId")] public string? SalaryId { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("isEstimate")] public bool IsEstimate { get; set; }
    [JsonPropertyName("amountPaid")] public decimal AmountPaid { get; set; }
    [JsonPropertyName("amountDue")] public decimal AmountDue { get; set; }
    [JsonPropertyName("locked")] public bool Locked { get; set; }
    [JsonPropertyName("lastPaidAt")] public string? LastPaidAt { get; set; }
    [JsonPropertyName("paymentMode")] public string? PaymentMode { get; set; }
    [JsonPropertyName("policy")] public SalaryBoardPolicy Policy { get; set; } = new();

    [JsonIgnore] public bool IsGenerated => !string.IsNullOrEmpty(SalaryId);
    [JsonIgnore] public string PeriodLabel => StaffDates.ShortRange(PeriodStart, PeriodEnd);
    [JsonIgnore] public string DueDateLabel => StaffDates.Short(DueDate);
    [JsonIgnore] public string StateLabel => StaffEnums.SalaryStateLabel(State);
    [JsonIgnore] public string AmountLabel => IsEstimate ? $"{Amount:N2} est." : $"{Amount:N2}";
    /// <summary>A pending salary with nothing to pay still has an advance / incentive to settle.</summary>
    [JsonIgnore] public string PayLabel => AmountDue > 0 ? "Pay" : "Settle ₹0";

    // ── Dashboard display ───────────────────────────────────────────
    /// <summary>Real length of this cycle (30, shorter for a final cycle, a calendar month for old records).</summary>
    [JsonIgnore]
    public int CycleDays =>
        POS.Client.Helpers.AttendanceDayCodes.ParseDayKey(PeriodStart) is { } from
        && POS.Client.Helpers.AttendanceDayCodes.ParseDayKey(PeriodEnd) is { } to
        && to >= from
            ? (to - from).Days + 1
            : SalaryCycle.DefaultDays;
    [JsonIgnore] public string DaysOfLabel => $"of {CycleDays}";
    [JsonIgnore]
    public string RoleStoreLabel => string.Join("  •  ",
        new[] { StaffEnums.RoleLabel(Staff.Role), string.IsNullOrWhiteSpace(Staff.StoreName) ? "Central" : Staff.StoreName }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
    [JsonIgnore]
    public string CycleLine => string.Join("  ·  ",
        new[] { PeriodLabel, $"due {DueDateLabel}" });
    [JsonIgnore]
    public string BaseLabel => Staff.PayBasis switch
    {
        "daily" => $"{Money(Staff.DailyRate > 0 ? Staff.DailyRate : Staff.SalaryAmount)}/day",
        "weekly" => $"{Money(Staff.SalaryAmount)}/wk",
        _ => Money(Staff.SalaryAmount),
    };
    [JsonIgnore] public string EarnedLabel => Earned is { } e ? $"earned {Money(e)}" : string.Empty;
    [JsonIgnore] public string AdditionsLabel => Additions is > 0 ? $"+{Money(Additions.Value)}" : "—";
    [JsonIgnore] public string DeductionsLabel => Deductions is > 0 ? $"-{Money(Deductions.Value)}" : "—";
    [JsonIgnore] public string NetLabel => Money(Amount);
    [JsonIgnore]
    public string NetNote => IsEstimate ? "estimate"
        : AmountPaid > 0 && AmountDue > 0 ? $"due {Money(AmountDue)}"
        : string.Empty;

    private static string Money(decimal amount) => POS.Client.Services.Export.ExportFormatting.FormatInr(amount);

    // ── Selection (bulk pay) ───────────────────────────────────────
    /// <summary>Only a payable salary with money due can join a batch payment.</summary>
    [JsonIgnore] public bool IsSelectable => ShowPay && AmountDue > 0;

    private bool _isSelected;
    [JsonIgnore]
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value && IsSelectable);
    }

    // ── Row actions: business policy AND the user's rights ─────────
    [JsonIgnore] public bool ShowGenerate { get; private set; }
    [JsonIgnore] public bool ShowRegenerate { get; private set; }
    [JsonIgnore] public bool ShowPay { get; private set; }
    [JsonIgnore] public bool ShowCancel { get; private set; }
    [JsonIgnore] public bool ShowPrint { get; private set; }
    [JsonIgnore] public bool ShowPayments { get; private set; }
    [JsonIgnore] public bool ShowLock { get; private set; }
    [JsonIgnore] public bool ShowUnlock { get; private set; }

    public SalaryBoardRow ApplyRights(bool canCreate, bool canUpdate)
    {
        ShowGenerate = Policy.CanGenerate && canCreate;
        ShowRegenerate = IsGenerated && Policy.CanRegenerate && canCreate;
        ShowPay = IsGenerated && Policy.CanPay && canUpdate;
        ShowCancel = IsGenerated && Policy.CanCancel && canUpdate;
        ShowPrint = IsGenerated && Policy.CanPrint;
        ShowPayments = IsGenerated;
        ShowLock = IsGenerated && Policy.CanLock && canUpdate && !Locked;
        ShowUnlock = IsGenerated && Policy.CanLock && canUpdate && Locked;
        return this;
    }
}

public class SalaryRunningRow
{
    [JsonPropertyName("staff")] public SalaryBoardStaff Staff { get; set; } = new();
    [JsonPropertyName("periodStart")] public string? PeriodStart { get; set; }
    [JsonPropertyName("periodEnd")] public string? PeriodEnd { get; set; }
    [JsonPropertyName("dueDate")] public string? DueDate { get; set; }
    [JsonPropertyName("dayNumber")] public int DayNumber { get; set; }
    [JsonPropertyName("presentSoFar")] public int PresentSoFar { get; set; }
    [JsonPropertyName("earnedSoFar")] public decimal EarnedSoFar { get; set; }

    [JsonIgnore] public string PeriodLabel => StaffDates.ShortRange(PeriodStart, PeriodEnd);
    [JsonIgnore] public string DueDateLabel => StaffDates.Long(DueDate);
    [JsonIgnore] public string DayLabel => $"Day {DayNumber} of {SalaryCycle.DefaultDays}";
}

public class SalaryPaymentEntry
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("paymentMode")] public string? PaymentMode { get; set; }
    [JsonPropertyName("paymentDate")] public string? PaymentDate { get; set; }
    [JsonPropertyName("transactionId")] public string? TransactionId { get; set; }
    [JsonPropertyName("note")] public string? Note { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }

    [JsonIgnore] public string DateLabel => StaffDates.InstantDate(PaymentDate);
    [JsonIgnore] public string ModeLabel => StaffEnums.PayModeLabel(PaymentMode ?? string.Empty);
}

/// <summary>What the deactivate call tells the screen: the final cycle that is now due, if any.</summary>
public class DeactivateStaffResult
{
    [JsonPropertyName("finalCycle")] public SalaryCycle? FinalCycle { get; set; }
}
