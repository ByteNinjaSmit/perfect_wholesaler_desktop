using System.Globalization;
using System.Windows.Data;

namespace POS.Client.Helpers;

/// <summary>
/// Bill date/time shown in India Standard Time, 12-hour clock ("05/12/2026 03:45 PM"), whatever time
/// zone the PC itself is set to. Used by every printed bill.
/// </summary>
public static class IstDateTime
{
    public const string DateTime12h = "dd/MM/yyyy hh:mm tt";
    public const string ShortDateTime12h = "dd/MM/yy hh:mm tt";
    public const string Time12h = "hh:mm tt";
    public const string DateOnly = "dd/MM/yy";

    private const string IstWindowsZoneId = "India Standard Time";
    private const string IstIanaZoneId = "Asia/Kolkata";
    private static readonly TimeSpan IstOffset = TimeSpan.FromMinutes(330);

    /// <summary>A timestamp from the app (local clock, or UTC when marked so) expressed as IST.</summary>
    public static DateTime ToIst(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        foreach (var id in new[] { IstWindowsZoneId, IstIanaZoneId })
        {
            try { return TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById(id)); }
            catch (TimeZoneNotFoundException) { /* try the next id */ }
            catch (InvalidTimeZoneException) { /* try the next id */ }
        }
        return utc + IstOffset;
    }

    /// <summary>Today's calendar date in IST (the business day), whatever the PC's own time zone says.</summary>
    public static DateTime Today => ToIst(ServerClock.UtcNow).Date;

    /// <summary>The current wall-clock time in IST (display only; not for values sent to the server).</summary>
    public static DateTime Now => ToIst(ServerClock.UtcNow);

    /// <summary>The server-corrected current instant as a local-kind value (what bill screens hold in memory).</summary>
    public static DateTime Instant => ServerClock.UtcNow.ToLocalTime();

    /// <summary>Formats in IST with AM/PM in capitals regardless of the PC's culture.</summary>
    public static string Format(DateTime value, string format = DateTime12h) =>
        ToIst(value).ToString(format, CultureInfo.InvariantCulture);
}

/// <summary>XAML: <c>{Binding BillDate, Converter={StaticResource IstDateTime}, ConverterParameter='hh:mm tt'}</c>.</summary>
public sealed class IstDateTimeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DateTime dt) return string.Empty;
        return IstDateTime.Format(dt, parameter as string ?? IstDateTime.DateTime12h);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
