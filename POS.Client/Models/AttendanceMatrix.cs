using System.Globalization;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>One attendance day (salary-preview chip or monthly-matrix cell).</summary>
public sealed class AttendanceDayCell
{
    public DateTime Date { get; init; }
    /// <summary>Server status or a derived one (unmarked / not_joined / future); see <see cref="AttendanceDayCodes"/>.</summary>
    public string Status { get; init; } = AttendanceDayCodes.Unmarked;
    public string CheckIn { get; init; } = string.Empty;
    public string CheckOut { get; init; } = string.Empty;
    /// <summary>The matrix lets this day be clicked to switch Present / Absent.</summary>
    public bool CanCorrect { get; init; }

    public int Day => Date.Day;
    public string Code => AttendanceDayCodes.For(Status).Code;
    public string Label => AttendanceDayCodes.For(Status).Label;

    public string ToolTipText
    {
        get
        {
            var text = $"{Date.ToString("ddd, dd MMM yyyy", CultureInfo.InvariantCulture)} · {Label}";
            if (HasTime(CheckIn)) text += $"\nIn {CheckIn}";
            if (HasTime(CheckOut)) text += HasTime(CheckIn) ? $" · Out {CheckOut}" : $"\nOut {CheckOut}";
            if (CanCorrect) text += "\nClick to correct";
            return text;
        }
    }

    private static bool HasTime(string t) => !string.IsNullOrWhiteSpace(t) && t != "—";
}

/// <summary>One staff row of the monthly matrix (one row today; the grid supports many).</summary>
public sealed class AttendanceMatrixRow
{
    public string StaffId { get; init; } = string.Empty;
    public string StaffName { get; init; } = string.Empty;
    public IReadOnlyList<AttendanceDayCell> Cells { get; init; } = Array.Empty<AttendanceDayCell>();
}

/// <summary>A day column header of the matrix ("05 Fri", shown rotated).</summary>
public sealed class AttendanceDayHeader
{
    public DateTime Date { get; init; }
    public int Index { get; init; }
    public string Text => Date.ToString("dd ddd", CultureInfo.InvariantCulture);
    public bool IsSunday => Date.DayOfWeek == DayOfWeek.Sunday;
}

/// <summary>A month choice of the matrix month picker.</summary>
public sealed class AttendanceMonthOption
{
    public DateTime Month { get; init; }
    public string Label => Month.ToString("MMM yyyy", CultureInfo.InvariantCulture);
    public override string ToString() => Label;
}

/// <summary>Day status from the salary preview (<c>days.list[]</c>: <c>{ date: 'YYYY-MM-DD', status }</c>).</summary>
public sealed class AttendanceDayDto
{
    [System.Text.Json.Serialization.JsonPropertyName("date")] public string Date { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
}
