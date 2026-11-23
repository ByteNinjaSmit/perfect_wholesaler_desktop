using System.Text.RegularExpressions;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// Converts a <see cref="FinancialYear"/> into the <c>fy</c> query value the GST endpoints accept.
/// The server validates <c>^\d{4}-\d{2}$</c> (e.g. <c>2026-27</c>); it rejects the FY ObjectId, and the stored
/// display name is <c>FY 2026-27</c>, so the label is extracted from the name.
/// </summary>
public static class GstFinancialYearParam
{
    private static readonly Regex Label = new(@"(?<!\d)(\d{4}-\d{2})(?!\d)", RegexOptions.Compiled);

    /// <summary>The <c>YYYY-YY</c> label for the FY, or null when none can be derived (omit the param).</summary>
    public static string? ToApiValue(FinancialYear? fy)
    {
        if (fy == null) return null;
        var m = Label.Match(fy.Name ?? string.Empty);
        if (m.Success) return m.Value;
        if (fy.StartDate.Year > 1900 && fy.EndDate.Year > 1900)
            return $"{fy.StartDate.Year}-{(fy.StartDate.Year + 1) % 100:00}";
        return null;
    }
}
