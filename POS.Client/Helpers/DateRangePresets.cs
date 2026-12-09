using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace POS.Client.Helpers;

/// <summary>Quick date-range choices offered by a filter bar.</summary>
public enum DateRangePreset
{
    AllTime,
    Today,
    Yesterday,
    Last7Days,
    /// <summary>The previous Monday-to-Sunday calendar week.</summary>
    LastWeek,
    ThisMonth,
    LastMonth,
    Last6Months,
    LastYear,
    /// <summary>The user types From / To themselves.</summary>
    Custom,
}

/// <summary>An inclusive range of calendar days (IST business days; time of day is ignored).</summary>
public readonly record struct DateRange(DateTime From, DateTime To)
{
    /// <summary>A range is valid when it does not end before it starts.</summary>
    public bool IsValid => From.Date <= To.Date;

    /// <summary>The server's query-string day format.</summary>
    public const string ApiDateFormat = "yyyy-MM-dd";

    public string FromParam => From.ToString(ApiDateFormat, CultureInfo.InvariantCulture);
    public string ToParam => To.ToString(ApiDateFormat, CultureInfo.InvariantCulture);
}

/// <summary>A chip label bound to a preset.</summary>
public sealed record DateRangeOption(DateRangePreset Preset, string Label);

/// <summary>A chip shown in the UI: the option plus whether it is the active selection.</summary>
public sealed partial class DateRangeChip : ObservableObject
{
    public DateRangeChip(DateRangeOption option) => Option = option;

    public DateRangeOption Option { get; }
    public DateRangePreset Preset => Option.Preset;
    public string Label => Option.Label;

    [ObservableProperty] private bool _isActive;
}

/// <summary>
/// Pure preset -> date-range rules (no clock, no UI) so they are unit-testable. Callers pass "today" in IST
/// (see <see cref="IstDateTime.Today"/>).
/// </summary>
public static class DateRangePresets
{
    /// <summary>Months covered by <see cref="DateRangePreset.Last6Months"/> (the current month + the 5 before it).</summary>
    public const int Last6MonthsSpan = 6;

    /// <summary>Days covered by <see cref="DateRangePreset.Last7Days"/> (today + the 6 before it).</summary>
    public const int Last7DaysSpan = 7;

    private const string MonthLabelFormat = "MMMM yyyy";
    private const string DayLabelFormat = "dd MMM yyyy";
    private const string RangeSeparator = " – ";
    private const string AllTimeLabel = "All time";

    /// <summary>The presets in display order.</summary>
    public static readonly IReadOnlyList<DateRangeOption> Options = new[]
    {
        new DateRangeOption(DateRangePreset.Today, "Today"),
        new DateRangeOption(DateRangePreset.Yesterday, "Yesterday"),
        new DateRangeOption(DateRangePreset.Last7Days, "Last 7 Days"),
        new DateRangeOption(DateRangePreset.LastWeek, "Last Week"),
        new DateRangeOption(DateRangePreset.ThisMonth, "This Month"),
        new DateRangeOption(DateRangePreset.LastMonth, "Last Month"),
        new DateRangeOption(DateRangePreset.Last6Months, "Last 6 Months"),
        new DateRangeOption(DateRangePreset.LastYear, "Last Year"),
        new DateRangeOption(DateRangePreset.Custom, "Custom"),
        new DateRangeOption(DateRangePreset.AllTime, "All Time"),
    };

    /// <summary>
    /// The range a preset stands for on <paramref name="today"/>; null for <see cref="DateRangePreset.AllTime"/>
    /// (no bounds) and <see cref="DateRangePreset.Custom"/> (user-entered).
    /// </summary>
    public static DateRange? Resolve(DateRangePreset preset, DateTime today)
    {
        var day = today.Date;
        return preset switch
        {
            DateRangePreset.Today => new DateRange(day, day),
            DateRangePreset.Yesterday => new DateRange(day.AddDays(-1), day.AddDays(-1)),
            DateRangePreset.Last7Days => new DateRange(day.AddDays(-(Last7DaysSpan - 1)), day),
            DateRangePreset.LastWeek => LastWeekOf(day),
            DateRangePreset.ThisMonth => ForMonth(day, day),
            DateRangePreset.LastMonth => ForMonth(day.AddMonths(-1), day),
            DateRangePreset.Last6Months => new DateRange(FirstOfMonth(day).AddMonths(-(Last6MonthsSpan - 1)), day),
            DateRangePreset.LastYear => new DateRange(new DateTime(day.Year - 1, 1, 1), new DateTime(day.Year - 1, 12, 31)),
            _ => null,
        };
    }

    /// <summary>Calendar months a rolling "Last 6 Months" window reaches back (<see cref="ResolveRolling"/>).</summary>
    public const int RollingLast6MonthsBack = 6;

    /// <summary>Calendar months a rolling "Last Year" window reaches back (<see cref="ResolveRolling"/>).</summary>
    public const int RollingLastYearMonthsBack = 12;

    /// <summary>
    /// Like <see cref="Resolve"/> but Last 6 Months / Last Year are ROLLING windows ending today:
    /// (today - N calendar months + 1 day) .. today. <c>AddMonths</c> clamps to the month end (31 Aug - 6 months =
    /// 28 Feb), and the +1 day keeps the window to at most 366 days. Every other preset resolves as in <see cref="Resolve"/>.
    /// </summary>
    public static DateRange? ResolveRolling(DateRangePreset preset, DateTime today)
    {
        var day = today.Date;
        return preset switch
        {
            DateRangePreset.Last6Months => new DateRange(day.AddMonths(-RollingLast6MonthsBack).AddDays(1), day),
            DateRangePreset.LastYear => new DateRange(day.AddMonths(-RollingLastYearMonthsBack).AddDays(1), day),
            _ => Resolve(preset, today),
        };
    }

    /// <summary>The Monday-to-Sunday week before the one containing <paramref name="day"/>.</summary>
    public static DateRange LastWeekOf(DateTime day)
    {
        var daysSinceMonday = ((int)day.DayOfWeek + 6) % 7;
        var thisMonday = day.Date.AddDays(-daysSinceMonday);
        return new DateRange(thisMonday.AddDays(-7), thisMonday.AddDays(-1));
    }

    /// <summary>
    /// The calendar month containing <paramref name="anyDayInMonth"/>, first to last day - capped at
    /// <paramref name="today"/> for the running month (nothing can be booked in the future).
    /// </summary>
    public static DateRange ForMonth(DateTime anyDayInMonth, DateTime today)
    {
        var first = FirstOfMonth(anyDayInMonth);
        var last = first.AddMonths(1).AddDays(-1);
        return new DateRange(first, last > today.Date ? today.Date : last);
    }

    /// <summary>The preset a stepped-to month corresponds to (This Month / Last Month), else null.</summary>
    public static DateRangePreset? PresetForMonth(DateTime anyDayInMonth, DateTime today)
    {
        var month = FirstOfMonth(anyDayInMonth);
        if (month == FirstOfMonth(today)) return DateRangePreset.ThisMonth;
        if (month == FirstOfMonth(today).AddMonths(-1)) return DateRangePreset.LastMonth;
        return null;
    }

    /// <summary>First day of the month containing <paramref name="day"/>.</summary>
    public static DateTime FirstOfMonth(DateTime day) => new(day.Year, day.Month, 1);

    /// <summary>
    /// Human label: "December 2026" for a whole (or running) calendar month, "All time" for no range, else
    /// "09 Dec 2026 – 09 Dec 2026".
    /// </summary>
    public static string Format(DateRange? range, DateTime today)
    {
        if (range is not { } r) return AllTimeLabel;
        var inv = CultureInfo.InvariantCulture;
        if (r.From.Day == 1 && r.From.Year == r.To.Year && r.From.Month == r.To.Month && r.To.Date == ForMonth(r.From, today).To)
            return r.From.ToString(MonthLabelFormat, inv);
        return $"{r.From.ToString(DayLabelFormat, inv)}{RangeSeparator}{r.To.ToString(DayLabelFormat, inv)}";
    }
}

/// <summary>Outcome of <see cref="DateRangeRules.Validate"/>: the usable range, or an inline error message.</summary>
public readonly record struct DateRangeCheck(DateRange Range, string? Error, bool WasClamped)
{
    public bool IsValid => Error is null;
}

/// <summary>Pure From/To validation shared by report filter bars (no clock, no UI).</summary>
public static class DateRangeRules
{
    /// <summary>Longest period a range report may cover (matches the Day Book server cap).</summary>
    public const int MaxRangeDays = 366;

    public const string FromAfterToMessage = "From date must not be after To date.";
    public const string FutureFromMessage = "From date cannot be in the future.";

    /// <summary>"Pick a period of at most 366 days (selected 400 days)."</summary>
    public static string TooLongMessage(int days, int maxDays) =>
        $"Pick a period of at most {maxDays} days (selected {days} days).";

    /// <summary>
    /// Clamps To to <paramref name="today"/> and checks From &lt;= To and the day cap. An invalid result still
    /// carries the (clamped) range so callers can show it.
    /// </summary>
    public static DateRangeCheck Validate(DateTime from, DateTime to, DateTime today, int maxDays = MaxRangeDays)
    {
        var f = from.Date;
        var t = to.Date;
        var clamped = t > today.Date;
        if (clamped) t = today.Date;
        var range = new DateRange(f, t);

        if (f > today.Date) return new DateRangeCheck(range, FutureFromMessage, clamped);
        if (f > t) return new DateRangeCheck(range, FromAfterToMessage, clamped);
        var days = (t - f).Days + 1;
        if (days > maxDays) return new DateRangeCheck(range, TooLongMessage(days, maxDays), clamped);
        return new DateRangeCheck(range, null, clamped);
    }

    /// <summary>"09/12/2026" for one day, "01/11/2026 – 30/11/2026" for a range (export / WhatsApp period label).</summary>
    public static string FormatPeriod(DateTime from, DateTime to, Func<DateTime, string> formatDay) =>
        from.Date == to.Date ? formatDay(from) : $"{formatDay(from)} – {formatDay(to)}";
}
