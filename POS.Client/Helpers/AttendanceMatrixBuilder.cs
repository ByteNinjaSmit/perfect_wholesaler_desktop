using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Pure builders for attendance day cells: the monthly matrix (from attendance list
/// records) and the salary-preview chips (from the server's <c>days.list</c>).
/// </summary>
public static class AttendanceMatrixBuilder
{
    /// <summary>One column header per day of the month (28–31).</summary>
    public static IReadOnlyList<AttendanceDayHeader> BuildHeaders(DateTime month) =>
        AttendanceDayCodes.MonthDays(month)
            .Select((d, i) => new AttendanceDayHeader { Date = d, Index = i })
            .ToList();

    /// <summary>
    /// A staff row for <paramref name="month"/>: every day gets a cell; a recorded day
    /// shows its status, the rest are classified (unmarked / before joining / upcoming).
    /// </summary>
    public static AttendanceMatrixRow BuildRow(
        string staffId,
        string staffName,
        DateTime month,
        IEnumerable<StaffAttendance>? records,
        DateTime? joiningDate,
        DateTime today)
    {
        var byDay = new Dictionary<string, StaffAttendance>(StringComparer.Ordinal);
        foreach (var r in records ?? Enumerable.Empty<StaffAttendance>())
        {
            var key = AttendanceDayCodes.DayKey(r.Date);
            if (key != null) byDay.TryAdd(key, r);
        }

        var cells = AttendanceDayCodes.MonthDays(month)
            .Select(day =>
            {
                byDay.TryGetValue(AttendanceDayCodes.DayKey(day), out var rec);
                return new AttendanceDayCell
                {
                    Date = day,
                    Status = AttendanceDayCodes.Classify(day, rec?.Status, joiningDate, today),
                    CheckIn = rec?.CheckInLabel ?? string.Empty,
                    CheckOut = rec?.CheckOutLabel ?? string.Empty,
                };
            })
            .ToList();

        return new AttendanceMatrixRow { StaffId = staffId, StaffName = staffName, Cells = cells };
    }

    /// <summary>Chips for the salary preview's per-day list; rows with an unreadable date are skipped.</summary>
    public static IReadOnlyList<AttendanceDayCell> FromPreviewDays(IEnumerable<AttendanceDayDto>? days) =>
        (days ?? Enumerable.Empty<AttendanceDayDto>())
            .Select(d => (Date: AttendanceDayCodes.ParseDayKey(d.Date), d.Status))
            .Where(d => d.Date.HasValue)
            .OrderBy(d => d.Date)
            .Select(d => new AttendanceDayCell
            {
                Date = d.Date!.Value,
                Status = string.IsNullOrWhiteSpace(d.Status) ? AttendanceDayCodes.Unmarked : d.Status,
            })
            .ToList();

    /// <summary>Per-status day counts of a set of cells.</summary>
    public static IReadOnlyDictionary<string, int> CountByStatus(IEnumerable<AttendanceDayCell> cells) =>
        cells.GroupBy(c => c.Status, StringComparer.OrdinalIgnoreCase)
             .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
}
