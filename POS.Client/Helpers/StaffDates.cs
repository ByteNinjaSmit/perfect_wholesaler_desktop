using System.Globalization;

namespace POS.Client.Helpers;

/// <summary>
/// How the staff screens show dates. Server day values ("2027-02-15" or ISO at UTC midnight)
/// are read from their date prefix, never converted through the PC's time zone.
/// </summary>
public static class StaffDates
{
    private const string LongFormat = "dd-MMM-yyyy";
    private const string ShortFormat = "dd-MMM";
    private const string MonthFormat = "MMM yyyy";
    /// <summary>Month query / body value of the payroll APIs.</summary>
    public const string MonthKeyFormat = "yyyy-MM";
    private const string Missing = "—";

    public static string Long(DateTime date) => date.ToString(LongFormat, CultureInfo.InvariantCulture);
    public static string Long(string? dayKey) => AttendanceDayCodes.ParseDayKey(dayKey) is { } d ? Long(d) : Missing;

    public static string Short(string? dayKey) =>
        AttendanceDayCodes.ParseDayKey(dayKey) is { } d ? d.ToString(ShortFormat, CultureInfo.InvariantCulture) : Missing;

    /// <summary>"15-Feb – 16-Mar".</summary>
    public static string ShortRange(string? from, string? to) => $"{Short(from)} – {Short(to)}";

    public static string Month(DateTime month) => month.ToString(MonthFormat, CultureInfo.InvariantCulture);
    public static string MonthKey(DateTime month) => month.ToString(MonthKeyFormat, CultureInfo.InvariantCulture);

    public static DateTime? ParseMonthKey(string? key) =>
        DateTime.TryParseExact(key, MonthKeyFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>A server instant (ISO) as an India-time clock value ("09:54 AM").</summary>
    public static string Time(string? iso) =>
        DateTime.TryParse(iso, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc)
            ? IstDateTime.Format(utc, IstDateTime.Time12h)
            : Missing;

    /// <summary>A server instant (ISO) as the India calendar date.</summary>
    public static string InstantDate(string? iso) =>
        DateTime.TryParse(iso, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc)
            ? IstDateTime.Format(utc, LongFormat)
            : Missing;
}
