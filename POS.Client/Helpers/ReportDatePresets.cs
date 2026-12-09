namespace POS.Client.Helpers;

/// <summary>
/// The quick date chips a report filter bar offers. Reuses <see cref="DateRangePresets"/> and drops the entries that
/// make no sense on a report with a financial-year picker: "Custom" (the From/To pickers are right there) and
/// "All Time" (the financial-year combo already snaps the range to the whole year).
/// </summary>
public static class ReportDatePresets
{
    /// <summary>Presets shown as chips, in display order.</summary>
    public static readonly IReadOnlyList<DateRangeOption> Options = DateRangePresets.Options
        .Where(o => o.Preset is not (DateRangePreset.Custom or DateRangePreset.AllTime))
        .ToList();

    /// <summary>The From/To a chip stands for on <paramref name="today"/> (IST); null for an unbounded preset.</summary>
    public static DateRange? Resolve(DateRangePreset preset, DateTime today) => DateRangePresets.Resolve(preset, today);

    /// <summary>
    /// Same as <see cref="Resolve"/> for every chip except Last 6 Months / Last Year, which roll back from today
    /// (see <see cref="DateRangePresets.ResolveRolling"/>). Used by reports that opt in (Day Book).
    /// </summary>
    public static DateRange? ResolveRolling(DateRangePreset preset, DateTime today) => DateRangePresets.ResolveRolling(preset, today);
}
