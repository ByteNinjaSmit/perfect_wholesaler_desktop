using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ─────────────────────────────────────────────────────────────────────────────
// Staff master + payroll read models. Field names/values mirror the server
// (modules/staff/*). Populated refs (storeId, userId, staffId) arrive as
// { _id, name, … } objects or, in a few cases, bare id strings — the custom
// converters normalise both shapes.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Lightweight populated staff reference returned on attendance/salary reads
/// (name + staffCode + role). Tolerates a bare id string or null.
/// </summary>
[JsonConverter(typeof(StaffRefConverter))]
public class StaffRef
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public string StaffCode { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    // Extra fields populated on the single-salary read (used by the salary slip).
    public string Email { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string BankAccount { get; set; } = string.Empty;
    public string Ifsc { get; set; } = string.Empty;
    public string UpiVpa { get; set; } = string.Empty;
    public string PanNumber { get; set; } = string.Empty;

    public bool HasValue => !string.IsNullOrWhiteSpace(Id);

    [JsonIgnore]
    public string Display =>
        string.IsNullOrWhiteSpace(StaffCode) ? Name : $"{Name} ({StaffCode})";
}

public class StaffRefConverter : JsonConverter<StaffRef?>
{
    public override StaffRef? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return null;
            case JsonTokenType.String:
                return new StaffRef { Id = reader.GetString() ?? string.Empty };
            case JsonTokenType.StartObject:
            {
                var r = new StaffRef();
                using var doc = JsonDocument.ParseValue(ref reader);
                var root = doc.RootElement;
                if (root.TryGetProperty("_id", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                    r.Id = idEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String)
                    r.Name = nameEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("staffCode", out var codeEl) && codeEl.ValueKind == JsonValueKind.String)
                    r.StaffCode = codeEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("role", out var roleEl) && roleEl.ValueKind == JsonValueKind.String)
                    r.Role = roleEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("mobile", out var mobEl) && mobEl.ValueKind == JsonValueKind.String)
                    r.Mobile = mobEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("email", out var emEl) && emEl.ValueKind == JsonValueKind.String)
                    r.Email = emEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("bankName", out var bnEl) && bnEl.ValueKind == JsonValueKind.String)
                    r.BankName = bnEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("bankAccount", out var baEl) && baEl.ValueKind == JsonValueKind.String)
                    r.BankAccount = baEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("ifsc", out var ifEl) && ifEl.ValueKind == JsonValueKind.String)
                    r.Ifsc = ifEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("upiVpa", out var upEl) && upEl.ValueKind == JsonValueKind.String)
                    r.UpiVpa = upEl.GetString() ?? string.Empty;
                if (root.TryGetProperty("panNumber", out var panEl) && panEl.ValueKind == JsonValueKind.String)
                    r.PanNumber = panEl.GetString() ?? string.Empty;
                return r;
            }
            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(Utf8JsonWriter writer, StaffRef? value, JsonSerializerOptions options)
    {
        if (value is null || !value.HasValue) writer.WriteNullValue();
        else writer.WriteStringValue(value.Id);
    }
}

/// <summary>
/// Lightweight salesman resolved by the sale screen (GET /sales/salesman-lookup).
/// Server returns { _id, staffCode, name, role } or null when nothing matches.
/// </summary>
public class SalesmanLookupResult
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("staffCode")] public string StaffCode { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
}

/// <summary>
/// Sales achievement for a salesman in a month, aggregated from the salesman
/// references stored on sales (GET /staff-incentive/achievement). Used to
/// auto-fill the incentive form's achievement figure.
/// </summary>
public class SalesAchievementResult
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("month")] public string Month { get; set; } = string.Empty;
    [JsonPropertyName("achievement")] public decimal Achievement { get; set; }
    [JsonPropertyName("billCount")] public int BillCount { get; set; }
}

public class Staff
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("userId")] public PopulatedRef? UserRef { get; set; }
    [JsonPropertyName("storeId")] public PopulatedRef? StoreRef { get; set; }
    [JsonPropertyName("warehouseId")] public PopulatedRef? WarehouseRef { get; set; }

    [JsonPropertyName("staffCode")] public string StaffCode { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;

    public override string ToString() => Name;
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = string.Empty;
    [JsonPropertyName("email")] public string Email { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = "salesman";

    [JsonPropertyName("salaryAmount")] public decimal SalaryAmount { get; set; }
    [JsonPropertyName("salaryFrequency")] public string SalaryFrequency { get; set; } = "monthly";
    [JsonPropertyName("dailyRate")] public decimal DailyRate { get; set; }
    [JsonPropertyName("overtimeAllowed")] public bool OvertimeAllowed { get; set; }
    [JsonPropertyName("overtimeRate")] public decimal OvertimeRate { get; set; }
    [JsonPropertyName("incentiveEligible")] public bool IncentiveEligible { get; set; } = true;
    [JsonPropertyName("shiftMinutes")] public int ShiftMinutes { get; set; } = 480;

    [JsonPropertyName("joiningDate")] public string? JoiningDate { get; set; }
    [JsonPropertyName("exitDate")] public string? ExitDate { get; set; }
    [JsonPropertyName("exitReason")] public string? ExitReason { get; set; }
    /// <summary>Set on rejoin: salary cycles restart from this day.</summary>
    [JsonPropertyName("cycleAnchorDate")] public string? CycleAnchorDate { get; set; }

    // ── Payroll summary (only when listed with include=payroll) ──────
    /// <summary>Outstanding advance / credit the staff still owes.</summary>
    [JsonPropertyName("creditBalance")] public decimal CreditBalance { get; set; }
    /// <summary>Earned in salary cycles that are not generated yet (including the running one).</summary>
    [JsonPropertyName("payableToDate")] public decimal PayableToDate { get; set; }
    [JsonPropertyName("payrollGenerated")] public bool PayrollGenerated { get; set; }
    [JsonPropertyName("dueCycles")] public int DueCycles { get; set; }
    [JsonPropertyName("runningCycle")] public SalaryCycle? RunningCycle { get; set; }

    [JsonPropertyName("bankName")] public string BankName { get; set; } = string.Empty;
    [JsonPropertyName("bankAccount")] public string BankAccount { get; set; } = string.Empty;
    [JsonPropertyName("ifsc")] public string Ifsc { get; set; } = string.Empty;
    [JsonPropertyName("upiVpa")] public string UpiVpa { get; set; } = string.Empty;
    [JsonPropertyName("panNumber")] public string PanNumber { get; set; } = string.Empty;
    [JsonPropertyName("aadhaarLast4")] public string AadhaarLast4 { get; set; } = string.Empty;

    [JsonPropertyName("address")] public string Address { get; set; } = string.Empty;
    [JsonPropertyName("emergencyContact")] public string EmergencyContact { get; set; } = string.Empty;
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;

    [JsonPropertyName("status")] public string Status { get; set; } = "active";
    [JsonPropertyName("createdAt")] public string? CreatedAt { get; set; }

    // ── Display helpers (list grid) ─────────────────────────────────
    [JsonIgnore] public string StoreName => StoreRef?.Name ?? "—";
    [JsonIgnore] public string RoleLabel => StaffEnums.RoleLabel(Role);
    [JsonIgnore] public string StatusLabel => StaffEnums.StatusLabel(Status);
    [JsonIgnore] public bool IsActive => Status == StaffEnums.StaffActive;
    [JsonIgnore] public bool IsLeft => !IsActive;
    /// <summary>"Left 10-Jan-2027" (just "Left" when no leaving date was recorded).</summary>
    [JsonIgnore]
    public string LeftLabel => AttendanceDayCodes.ParseDayKey(ExitDate) is { } d
        ? $"{StaffEnums.LeftLabel} {StaffDates.Long(d)}"
        : StaffEnums.LeftLabel;
    /// <summary>Staff-list status column: "Active" or "Left dd-MMM-yyyy".</summary>
    [JsonIgnore] public string EmploymentLabel => IsLeft ? LeftLabel : StatusLabel;
    [JsonIgnore]
    public string PayLabel => SalaryFrequency == "daily" || (SalaryAmount <= 0 && DailyRate > 0)
        ? $"₹{DailyRate:N0}/day"
        : $"₹{SalaryAmount:N0}/{(SalaryFrequency == "weekly" ? "wk" : "mo")}";
}

public class StaffAttendance
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("staffId")] public StaffRef? StaffRef { get; set; }
    [JsonPropertyName("storeId")] public PopulatedRef? StoreRef { get; set; }
    [JsonPropertyName("date")] public string? Date { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "present";
    [JsonPropertyName("checkInAt")] public string? CheckInAt { get; set; }
    [JsonPropertyName("checkOutAt")] public string? CheckOutAt { get; set; }
    [JsonPropertyName("workedMinutes")] public int WorkedMinutes { get; set; }
    [JsonPropertyName("overtimeMinutes")] public int OvertimeMinutes { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;

    [JsonIgnore] public string StaffName => StaffRef?.Display ?? "—";
    [JsonIgnore] public string DateLabel => FormatDate(Date);
    [JsonIgnore] public string StatusLabel => StaffEnums.AttendanceLabel(AttendanceDayCodes.Normalize(Status));
    [JsonIgnore] public string CheckInLabel => FormatTime(CheckInAt);
    [JsonIgnore] public string CheckOutLabel => FormatTime(CheckOutAt);
    /// <summary>Only today's row that is checked in and not yet out can be checked out (server rule).</summary>
    [JsonIgnore]
    public bool CanCheckOut => !string.IsNullOrEmpty(CheckInAt)
        && string.IsNullOrEmpty(CheckOutAt)
        && Date is { Length: >= 10 }
        && Date[..10] == POS.Client.Helpers.IstDateTime.Today.ToString("yyyy-MM-dd");
    [JsonIgnore]
    public string WorkedLabel => WorkedMinutes <= 0
        ? "—"
        : $"{WorkedMinutes / 60}h {WorkedMinutes % 60}m";

    private static string FormatDate(string? iso) =>
        DateTime.TryParse(iso, out var d) ? d.ToLocalTime().ToString("dd-MMM-yyyy") : "—";

    private static string FormatTime(string? iso) =>
        DateTime.TryParse(iso, out var d) ? d.ToLocalTime().ToString("hh:mm tt") : "—";
}

/// <summary>Dry-run salary from POST staff/salary/preview (one 30-day cycle).</summary>
public class SalaryPreview
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("cycle")] public SalaryCycle? Cycle { get; set; }
    [JsonPropertyName("asOf")] public string? AsOf { get; set; }
    [JsonPropertyName("payBasis")] public string PayBasis { get; set; } = "monthly";
    [JsonPropertyName("perDayRate")] public decimal PerDayRate { get; set; }
    [JsonPropertyName("days")] public SalaryPreviewDays Days { get; set; } = new();
    [JsonPropertyName("basic")] public decimal Basic { get; set; }
    [JsonPropertyName("overtime")] public decimal Overtime { get; set; }
    [JsonPropertyName("incentive")] public decimal Incentive { get; set; }
    [JsonPropertyName("bonus")] public decimal Bonus { get; set; }
    [JsonPropertyName("penalty")] public decimal Penalty { get; set; }
    [JsonPropertyName("deductionOther")] public decimal DeductionOther { get; set; }
    [JsonPropertyName("gross")] public decimal Gross { get; set; }
    [JsonPropertyName("advance")] public SalaryPreviewAdvance Advance { get; set; } = new();
    [JsonPropertyName("netPayable")] public decimal NetPayable { get; set; }
    [JsonPropertyName("warnings")] public List<string> Warnings { get; set; } = new();
    [JsonPropertyName("alreadyGenerated")] public SalaryPreviewExisting? AlreadyGenerated { get; set; }

    [JsonIgnore] public string AsOfLabel => DateTime.TryParse(AsOf, out var d) ? d.ToUniversalTime().ToString("dd-MMM-yyyy") : "—";
    [JsonIgnore] public string CycleLabel => Cycle?.Label ?? string.Empty;
    [JsonIgnore] public string DaysLabel =>
        $"Present {Days.Present} · Absent {Days.Absent} · Not marked {Days.Unmarked} · Payable {Days.PayableDays} of {Cycle?.CycleDays ?? SalaryCycle.DefaultDays} days";
    [JsonIgnore] public string EarnedLabel => $"Earned ({Days.PayableDays} days × ₹{PerDayRate:N2})";
    [JsonIgnore] public bool HasOvertime => Overtime > 0;
    [JsonIgnore] public string WarningsText => string.Join(Environment.NewLine, Warnings);
    [JsonIgnore] public bool HasWarnings => Warnings.Count > 0;
}

public class SalaryPreviewDays
{
    [JsonPropertyName("present")] public int Present { get; set; }
    [JsonPropertyName("absent")] public int Absent { get; set; }
    [JsonPropertyName("unmarked")] public int Unmarked { get; set; }
    [JsonPropertyName("elapsed")] public int Elapsed { get; set; }
    [JsonPropertyName("payableDays")] public int PayableDays { get; set; }

    /// <summary>Per-day statuses of the period (server <c>days.list</c>); empty when an older server omits it.</summary>
    [JsonPropertyName("list")] public List<AttendanceDayDto>? List { get; set; }

    private IReadOnlyList<AttendanceDayCell>? _cells;
    /// <summary>Coloured day chips built from <see cref="List"/>.</summary>
    [JsonIgnore] public IReadOnlyList<AttendanceDayCell> Cells => _cells ??= AttendanceMatrixBuilder.FromPreviewDays(List);
    [JsonIgnore] public bool HasCells => Cells.Count > 0;
}

public class SalaryPreviewAdvance
{
    [JsonPropertyName("openBalance")] public decimal OpenBalance { get; set; }
    [JsonPropertyName("reservedByUnpaidSalaries")] public decimal ReservedByUnpaidSalaries { get; set; }
    [JsonPropertyName("deducted")] public decimal Deducted { get; set; }
}

public class SalaryPreviewExisting
{
    [JsonPropertyName("salaryId")] public string SalaryId { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
}

public class StaffSalary
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("staffId")] public StaffRef? StaffRef { get; set; }
    [JsonPropertyName("storeId")] public PopulatedRef? StoreRef { get; set; }
    [JsonPropertyName("periodStart")] public string? PeriodStart { get; set; }
    [JsonPropertyName("periodEnd")] public string? PeriodEnd { get; set; }
    [JsonPropertyName("periodLabel")] public string PeriodLabel { get; set; } = string.Empty;

    [JsonPropertyName("basic")] public decimal Basic { get; set; }
    [JsonPropertyName("bonus")] public decimal Bonus { get; set; }
    [JsonPropertyName("overtime")] public decimal Overtime { get; set; }
    [JsonPropertyName("incentive")] public decimal Incentive { get; set; }
    [JsonPropertyName("deductionLeave")] public decimal DeductionLeave { get; set; }
    [JsonPropertyName("deductionAdvance")] public decimal DeductionAdvance { get; set; }
    [JsonPropertyName("deductionPenalty")] public decimal DeductionPenalty { get; set; }
    [JsonPropertyName("deductionOther")] public decimal DeductionOther { get; set; }
    [JsonPropertyName("netPayable")] public decimal NetPayable { get; set; }
    [JsonPropertyName("amountPaid")] public decimal AmountPaid { get; set; }

    [JsonPropertyName("daysWorked")] public int DaysWorked { get; set; }
    [JsonPropertyName("daysAbsent")] public int DaysAbsent { get; set; }
    [JsonPropertyName("daysLeave")] public int DaysLeave { get; set; }
    [JsonPropertyName("daysHalf")] public int DaysHalf { get; set; }

    [JsonPropertyName("status")] public string Status { get; set; } = "pending";
    /// <summary>Server-computed state (pending / partial / paid / nothing_due).</summary>
    [JsonPropertyName("state")] public string? State { get; set; }
    [JsonPropertyName("payableDays")] public int PayableDays { get; set; }
    [JsonPropertyName("perDayRate")] public decimal PerDayRate { get; set; }
    [JsonPropertyName("payBasis")] public string? PayBasis { get; set; }
    [JsonPropertyName("isFinal")] public bool IsFinal { get; set; }
    [JsonPropertyName("cancelReason")] public string? CancelReason { get; set; }
    /// <summary>Only on the single-salary read.</summary>
    [JsonPropertyName("payments")] public List<SalaryPaymentEntry>? Payments { get; set; }
    /// <summary>Bonuses given on their own during this period. Never part of the salary's amounts.</summary>
    [JsonPropertyName("separateBonuses")] public List<StaffBonusRecord>? SeparateBonuses { get; set; }
    [JsonPropertyName("paidAt")] public string? PaidAt { get; set; }
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = string.Empty;
    [JsonPropertyName("locked")] public bool Locked { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [JsonPropertyName("createdAt")] public string? CreatedAt { get; set; }

    [JsonIgnore] public string StaffName => StaffRef?.Display ?? "—";
    [JsonIgnore] public string StoreName => StoreRef?.Name ?? "—";
    [JsonIgnore]
    public string EffectiveState => Status == StaffEnums.StateCancelled || string.IsNullOrEmpty(State) ? Status : State!;
    [JsonIgnore] public string StatusLabel => StaffEnums.SalaryStateLabel(EffectiveState);
    /// <summary>Old records counted half days separately; they are full present days now.</summary>
    [JsonIgnore] public int PresentDaysDisplay => DaysWorked + DaysHalf;
    [JsonIgnore] public int AbsentDaysDisplay => DaysAbsent + DaysLeave;
    [JsonIgnore] public decimal AmountDue => Math.Max(0, NetPayable - AmountPaid);
    [JsonIgnore] public decimal TotalDeductions => DeductionLeave + DeductionAdvance + DeductionPenalty + DeductionOther;
    [JsonIgnore]
    public bool IsPayable => EffectiveState is StaffEnums.StatePending or StaffEnums.StatePartial or "partially_paid" or "draft";
}

/// <summary>Bulk payroll generation outcome (POST /staff/salary/generate-batch).</summary>
public class PayrollBatchResult
{
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("created")] public int Created { get; set; }
    [JsonPropertyName("skipped")] public int Skipped { get; set; }
    [JsonPropertyName("failed")] public int Failed { get; set; }
    [JsonPropertyName("cycles")] public int Cycles { get; set; }
    [JsonPropertyName("errors")] public List<PayrollBatchError> Errors { get; set; } = new();
}

public class PayrollBatchError
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("periodStart")] public string? PeriodStart { get; set; }
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
}
