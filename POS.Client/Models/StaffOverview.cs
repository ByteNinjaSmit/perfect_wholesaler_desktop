using System.Text.Json.Serialization;

namespace POS.Client.Models;

// Read model of GET staff/overview: one row per person with today, the running cycle and the money.
// Money fields are null when the user may not see them.

public class StaffOverview
{
    [JsonPropertyName("today")] public string? Today { get; set; }
    [JsonPropertyName("totals")] public StaffOverviewTotals Totals { get; set; } = new();
    [JsonPropertyName("rows")] public List<StaffOverviewRow> Rows { get; set; } = new();
}

public class StaffOverviewTotals
{
    [JsonPropertyName("staff")] public int Staff { get; set; }
    [JsonPropertyName("present")] public int? Present { get; set; }
    [JsonPropertyName("absent")] public int? Absent { get; set; }
    [JsonPropertyName("notMarked")] public int? NotMarked { get; set; }
    [JsonPropertyName("checkedOut")] public int? CheckedOut { get; set; }
    [JsonPropertyName("earnedSoFar")] public decimal? EarnedSoFar { get; set; }
    [JsonPropertyName("salaryDue")] public decimal? SalaryDue { get; set; }
    [JsonPropertyName("salaryDueCount")] public int? SalaryDueCount { get; set; }
    [JsonPropertyName("advance")] public decimal? Advance { get; set; }
    [JsonPropertyName("advanceCount")] public int? AdvanceCount { get; set; }
}

public class StaffOverviewRow
{
    [JsonPropertyName("staff")] public Staff Staff { get; set; } = new();
    /// <summary>Null for people who have left.</summary>
    [JsonPropertyName("today")] public StaffTodayState? Today { get; set; }
    [JsonPropertyName("cycle")] public StaffCycleState? Cycle { get; set; }
    [JsonPropertyName("salaryDue")] public StaffSalaryDue? SalaryDue { get; set; }
    [JsonPropertyName("advance")] public decimal? Advance { get; set; }
}

public class StaffTodayState
{
    /// <summary>One of the <see cref="AttendanceBoardRow"/> states.</summary>
    [JsonPropertyName("state")] public string State { get; set; } = AttendanceBoardRow.NotMarked;
    [JsonPropertyName("checkInAt")] public string? CheckInAt { get; set; }
    [JsonPropertyName("checkOutAt")] public string? CheckOutAt { get; set; }
}

public class StaffCycleState
{
    [JsonPropertyName("periodStart")] public string? PeriodStart { get; set; }
    [JsonPropertyName("periodEnd")] public string? PeriodEnd { get; set; }
    [JsonPropertyName("dueDate")] public string? DueDate { get; set; }
    [JsonPropertyName("dayNumber")] public int DayNumber { get; set; }
    [JsonPropertyName("days")] public int Days { get; set; } = SalaryCycle.DefaultDays;
    [JsonPropertyName("present")] public int? Present { get; set; }
    [JsonPropertyName("absent")] public int? Absent { get; set; }
    [JsonPropertyName("earned")] public decimal? Earned { get; set; }
}

public class StaffSalaryDue
{
    [JsonPropertyName("amount")] public decimal? Amount { get; set; }
    [JsonPropertyName("isEstimate")] public bool IsEstimate { get; set; }
    [JsonPropertyName("cycles")] public int Cycles { get; set; }
    [JsonPropertyName("oldest")] public StaffDueCycle? Oldest { get; set; }
}

public class StaffDueCycle
{
    [JsonPropertyName("periodStart")] public string? PeriodStart { get; set; }
    [JsonPropertyName("periodEnd")] public string? PeriodEnd { get; set; }
    [JsonPropertyName("dueDate")] public string? DueDate { get; set; }
    [JsonPropertyName("state")] public string? State { get; set; }
    /// <summary>Set once the cycle's salary is generated.</summary>
    [JsonPropertyName("salaryId")] public string? SalaryId { get; set; }
}
