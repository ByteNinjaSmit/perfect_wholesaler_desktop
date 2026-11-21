using System.Globalization;

namespace POS.Client.Services.Export;

/// <summary>Indian-locale rendering shared by the PDF writer and the "text" fallbacks.</summary>
public static class ExportFormatting
{
    public const string RupeeSign = "₹";
    public const string DateFormat = "dd-MM-yyyy";
    public const string DateTimeFormat = "dd-MM-yyyy hh:mm tt";
    public const string EmptyCell = "";
    public const string YesText = "Yes";
    public const string NoText = "No";

    /// <summary>Excel number formats (Indian digit grouping for currency).</summary>
    public const string XlsxCurrencyFormat =
        "[>=10000000]\"₹\"##\\,##\\,##\\,##0.00;[>=100000]\"₹\"##\\,##\\,##0.00;\"₹\"##,##0.00";
    public const string XlsxIntegerFormat = "#,##0";
    public const string XlsxDecimalFormat = "#,##0.00";
    public const string XlsxPercentFormat = "0.00%";
    public const string XlsxDateFormat = "dd-mm-yyyy";
    public const string XlsxDateTimeFormat = "dd-mm-yyyy hh:mm AM/PM";

    private const string NumberPattern = "#,##0.00";
    private const string IntegerPattern = "#,##0";
    private const string PercentPattern = "0.00";

    public static readonly CultureInfo Indian = CultureInfo.GetCultureInfo("en-IN");

    private const string IstWindowsZoneId = "India Standard Time";
    private static readonly TimeSpan IstOffset = TimeSpan.FromMinutes(330);

    /// <summary>Current India Standard Time, independent of the PC's own time zone.</summary>
    public static DateTime NowIst()
    {
        try { return TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, IstWindowsZoneId); }
        catch (TimeZoneNotFoundException) { return DateTime.UtcNow + IstOffset; }
    }

    /// <summary>₹1,23,456.78 (negative amounts render as -₹1,234.00).</summary>
    public static string FormatInr(decimal amount) =>
        (amount < 0 ? "-" : string.Empty) + RupeeSign + Math.Abs(amount).ToString(NumberPattern, Indian);

    public static string FormatDate(DateTime value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);

    public static string FormatDateTime(DateTime value) => value.ToString(DateTimeFormat, CultureInfo.InvariantCulture);

    /// <summary>"Generated 21-11-2026 03:45 PM IST by Name".</summary>
    public static string FormatGenerated(DateTime generatedAt, string? by, string zone) =>
        $"Generated {FormatDateTime(generatedAt)} {zone}" + (string.IsNullOrWhiteSpace(by) ? string.Empty : $" by {by}");

    /// <summary>"Period: 01-11-2026 to 21-11-2026  |  Store: All Stores".</summary>
    public static string FormatFilters(IEnumerable<(string Label, string Value)> filters) =>
        string.Join("  |  ", filters.Select(f => $"{f.Label}: {f.Value}"));

    /// <summary>Converts a cell value to a decimal; null when it is not numeric.</summary>
    public static decimal? ToDecimal(object? value) => value switch
    {
        null => null,
        decimal d => d,
        int i => i,
        long l => l,
        double db => double.IsFinite(db) ? (decimal)db : null,
        float f => float.IsFinite(f) ? (decimal)f : null,
        short s => s,
        byte b => b,
        string str when decimal.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => null,
    };

    public static DateTime? ToDate(object? value) => value switch
    {
        DateTime dt => dt,
        DateTimeOffset dto => dto.LocalDateTime,
        _ => null,
    };

    /// <summary>Display text for one cell (used by the PDF table and column sizing).</summary>
    public static string FormatCell(ExportCellKind kind, object? value)
    {
        if (value is null) return EmptyCell;
        switch (kind)
        {
            case ExportCellKind.Currency:
                return ToDecimal(value) is { } c ? FormatInr(c) : EmptyCell;
            case ExportCellKind.Integer:
                return ToDecimal(value) is { } n ? Math.Round(n, MidpointRounding.AwayFromZero).ToString(IntegerPattern, Indian) : EmptyCell;
            case ExportCellKind.Decimal:
                return ToDecimal(value) is { } d ? d.ToString(NumberPattern, Indian) : EmptyCell;
            case ExportCellKind.Percent:
                return ToDecimal(value) is { } p ? p.ToString(PercentPattern, Indian) + "%" : EmptyCell;
            case ExportCellKind.Date:
                return ToDate(value) is { } dt ? FormatDate(dt) : EmptyCell;
            case ExportCellKind.DateTime:
                return ToDate(value) is { } dtt ? FormatDateTime(dtt) : EmptyCell;
            case ExportCellKind.Boolean:
                return value is bool b ? (b ? YesText : NoText) : EmptyCell;
            default:
                return value.ToString() ?? EmptyCell;
        }
    }

    public static bool IsNumeric(ExportCellKind kind) =>
        kind is ExportCellKind.Integer or ExportCellKind.Decimal or ExportCellKind.Currency or ExportCellKind.Percent;
}
