using System.Globalization;

namespace POS.Client.Helpers;

/// <summary>
/// Single source for how one attendance day is shown (salary-preview chips and the
/// monthly matrix): status → short code + label. Colours live in
/// <c>Views/Staff/AttendanceDayResources.xaml</c>, keyed on the same status values.
/// Day keys are always the <c>yyyy-MM-dd</c> prefix of the server date (IST day at
/// UTC midnight), never a local DateTime conversion.
/// </summary>
public static class AttendanceDayCodes
{
    // Server attendance statuses (staff-attendance.model.ts).
    public const string Present = "present";
    public const string Absent = "absent";
    public const string HalfDay = "half_day";
    public const string Leave = "leave";
    public const string Holiday = "holiday";
    public const string WeekOff = "week_off";
    // Derived (no record).
    public const string Unmarked = "unmarked";
    public const string NotJoined = "not_joined";
    public const string Future = "future";

    public const string DayKeyFormat = "yyyy-MM-dd";

    public sealed record DayCode(string Status, string Code, string Label);

    private static readonly IReadOnlyDictionary<string, DayCode> Codes = new Dictionary<string, DayCode>(StringComparer.OrdinalIgnoreCase)
    {
        [Present] = new(Present, "P", "Present"),
        [Absent] = new(Absent, "A", "Absent"),
        [HalfDay] = new(HalfDay, "H", "Half Day"),
        [Leave] = new(Leave, "L", "Leave"),
        [Holiday] = new(Holiday, "HO", "Holiday"),
        [WeekOff] = new(WeekOff, "WO", "Week Off"),
        [Unmarked] = new(Unmarked, "–", "Not marked"),
        [NotJoined] = new(NotJoined, "·", "Before joining"),
        [Future] = new(Future, string.Empty, "Not marked yet"),
    };

    /// <summary>Statuses listed in the legend, in display order.</summary>
    public static readonly IReadOnlyList<string> LegendStatuses = new[]
    {
        Present, Absent, HalfDay, Leave, Holiday, WeekOff, Unmarked, NotJoined,
    };

    /// <summary>Code + label for a status; an unknown status shows as itself.</summary>
    public static DayCode For(string? status)
    {
        if (!string.IsNullOrWhiteSpace(status) && Codes.TryGetValue(status.Trim(), out var code)) return code;
        var s = status?.Trim() ?? string.Empty;
        return new DayCode(s, s.Length == 0 ? string.Empty : "?", TextHumanizer.Humanize(s));
    }

    /// <summary>The <c>yyyy-MM-dd</c> day key of a server date ("2026-12-05T00:00:00.000Z" → "2026-12-05").</summary>
    public static string? DayKey(string? isoDate) =>
        isoDate is { Length: >= 10 } && DateTime.TryParseExact(isoDate[..10], DayKeyFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? isoDate[..10]
            : null;

    public static string DayKey(DateTime date) => date.ToString(DayKeyFormat, CultureInfo.InvariantCulture);

    /// <summary>Parses a day key back to a date (date part only).</summary>
    public static DateTime? ParseDayKey(string? key) =>
        DayKey(key) is { } k ? DateTime.ParseExact(k, DayKeyFormat, CultureInfo.InvariantCulture) : null;

    /// <summary>First day of the month containing <paramref name="date"/>.</summary>
    public static DateTime MonthStart(DateTime date) => new(date.Year, date.Month, 1);

    /// <summary>Every day of the month (28–31 entries).</summary>
    public static IReadOnlyList<DateTime> MonthDays(DateTime month)
    {
        var start = MonthStart(month);
        var count = DateTime.DaysInMonth(start.Year, start.Month);
        return Enumerable.Range(0, count).Select(i => start.AddDays(i)).ToList();
    }

    /// <summary>
    /// Status of one day: the recorded status when a record exists; otherwise
    /// future (after today), not joined (before joining) or unmarked.
    /// </summary>
    public static string Classify(DateTime day, string? recordedStatus, DateTime? joiningDate, DateTime today)
    {
        if (!string.IsNullOrWhiteSpace(recordedStatus)) return recordedStatus.Trim();
        if (day.Date > today.Date) return Future;
        if (joiningDate.HasValue && day.Date < joiningDate.Value.Date) return NotJoined;
        // Today without a record is still open for marking: shown blank, not as a gap.
        if (day.Date == today.Date) return Future;
        return Unmarked;
    }
}
