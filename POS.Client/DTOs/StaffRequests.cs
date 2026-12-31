using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

// ─────────────────────────────────────────────────────────────────────────────
// Write DTOs for the Staff Management module. Optional/nullable props are dropped
// on serialize (WhenWritingNull) because the server's zod schemas reject `null`
// for optional fields — blanks must arrive as `undefined`.
// ─────────────────────────────────────────────────────────────────────────────

// ── Staff master (POST /staff, PATCH /staff/:id) ────────────────────
public class StaffSaveRequest
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = "salesman";

    [JsonPropertyName("staffCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StaffCode { get; set; }

    [JsonPropertyName("mobile")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Mobile { get; set; }

    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

    // null => central (no store). Sent only when chosen.
    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    [JsonPropertyName("salaryAmount")] public decimal SalaryAmount { get; set; }
    [JsonPropertyName("salaryFrequency")] public string SalaryFrequency { get; set; } = "monthly";
    [JsonPropertyName("dailyRate")] public decimal DailyRate { get; set; }
    [JsonPropertyName("overtimeAllowed")] public bool OvertimeAllowed { get; set; }
    [JsonPropertyName("overtimeRate")] public decimal OvertimeRate { get; set; }
    [JsonPropertyName("incentiveEligible")] public bool IncentiveEligible { get; set; } = true;

    [JsonPropertyName("shiftMinutes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ShiftMinutes { get; set; }

    /// <summary>Create only: advance/credit the staff already owes, recorded as an opening advance.</summary>
    [JsonPropertyName("openingAdvance")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? OpeningAdvance { get; set; }

    [JsonPropertyName("joiningDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? JoiningDate { get; set; }

    [JsonPropertyName("bankName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BankName { get; set; }

    [JsonPropertyName("bankAccount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BankAccount { get; set; }

    [JsonPropertyName("ifsc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Ifsc { get; set; }

    [JsonPropertyName("upiVpa")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UpiVpa { get; set; }

    [JsonPropertyName("panNumber")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PanNumber { get; set; }

    [JsonPropertyName("aadhaarLast4")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AadhaarLast4 { get; set; }

    [JsonPropertyName("address")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Address { get; set; }

    [JsonPropertyName("emergencyContact")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EmergencyContact { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

// ── Attendance ──────────────────────────────────────────────────────
public class MarkAttendanceRequest
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = "present";

    [JsonPropertyName("date")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Date { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

public class CheckOutRequest
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
}

// ── Salary ──────────────────────────────────────────────────────────
/// <summary>Body of POST staff/salary/preview and /generate. A salary period is the staff's 30-day cycle.</summary>
public class GenerateSalaryRequest
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;

    /// <summary>First day of the cycle (yyyy-MM-dd). Preview may omit it (oldest due, else running).</summary>
    [JsonPropertyName("periodStart")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PeriodStart { get; set; }

    /// <summary>Preview only: recalculate an already generated salary.</summary>
    [JsonPropertyName("salaryId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SalaryId { get; set; }

    [JsonPropertyName("bonus")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Bonus { get; set; }

    [JsonPropertyName("penalty")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Penalty { get; set; }

    [JsonPropertyName("deductionOther")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? DeductionOther { get; set; }

    [JsonPropertyName("autoDeductAdvances")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AutoDeductAdvances { get; set; }

    [JsonPropertyName("advanceToCut")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? AdvanceToCut { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

/// <summary>POST staff/salary/:id/regenerate - recompute the stored period in place.</summary>
public class RegenerateSalaryRequest
{
    [JsonPropertyName("bonus")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Bonus { get; set; }

    [JsonPropertyName("penalty")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Penalty { get; set; }

    [JsonPropertyName("deductionOther")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? DeductionOther { get; set; }

    [JsonPropertyName("autoDeductAdvances")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AutoDeductAdvances { get; set; }

    [JsonPropertyName("advanceToCut")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? AdvanceToCut { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

public class CancelSalaryRequest
{
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
}

public class GeneratePayrollBatchRequest
{
    /// <summary>yyyy-MM: every due cycle ending up to this month is generated.</summary>
    [JsonPropertyName("month")] public string Month { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    [JsonPropertyName("staffIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? StaffIds { get; set; }

    [JsonPropertyName("autoDeductAdvances")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AutoDeductAdvances { get; set; }
}

// ── Staff leaving / rejoining ───────────────────────────────────────
public class DeactivateStaffRequest
{
    [JsonPropertyName("leavingDate")] public string LeavingDate { get; set; } = string.Empty;

    [JsonPropertyName("reason")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; set; }
}

public class ReactivateStaffRequest
{
    [JsonPropertyName("rejoinDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RejoinDate { get; set; }

    [JsonPropertyName("enableLogin")] public bool EnableLogin { get; set; } = true;
}

public class PaySalaryRequest
{
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = "cash";

    [JsonPropertyName("amount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Amount { get; set; }

    /// <summary>Cash &amp; Bank account the salary is paid from.</summary>
    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

    [JsonPropertyName("paidAt")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PaidAt { get; set; }

    [JsonPropertyName("transactionId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TransactionId { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

public class LockSalaryRequest
{
    [JsonPropertyName("lock")] public bool Lock { get; set; }
}

// ── Incentive (POST /staff-incentive) ───────────────────────────────
public class UpsertIncentiveRequest
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("month")] public string Month { get; set; } = string.Empty;
    [JsonPropertyName("target")] public decimal Target { get; set; }
    [JsonPropertyName("achievement")] public decimal Achievement { get; set; }
    [JsonPropertyName("bonusPercent")] public decimal BonusPercent { get; set; }
    [JsonPropertyName("bonusFlat")] public decimal BonusFlat { get; set; }

    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

// ── Cash advance ────────────────────────────────────────────────────
public class CreateAdvanceRequest
{
    [JsonPropertyName("counterpartyType")] public string CounterpartyType { get; set; } = "staff";
    [JsonPropertyName("counterpartyId")] public string CounterpartyId { get; set; } = string.Empty;
    [JsonPropertyName("counterpartyName")] public string CounterpartyName { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = "cash";

    /// <summary>Cash &amp; Bank account the principal leaves.</summary>
    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    [JsonPropertyName("issueDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IssueDate { get; set; }

    [JsonPropertyName("dueDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DueDate { get; set; }

    [JsonPropertyName("reason")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; set; }

    [JsonPropertyName("notes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

public class RepayAdvanceRequest
{
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = "cash";

    /// <summary>Cash &amp; Bank account the repayment is deposited into.</summary>
    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }

    [JsonPropertyName("date")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Date { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}
