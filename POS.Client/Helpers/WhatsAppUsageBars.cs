using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>One bar of the day-wise sparkline (oldest day first).</summary>
public sealed class WhatsAppDayBar
{
    public string Date { get; init; } = string.Empty;
    public int Sent { get; init; }
    public int Failed { get; init; }
    public int Total { get; init; }
    /// <summary>Height of the "sent" segment.</summary>
    public double SentHeight { get; init; }
    /// <summary>Height of the "not sent" segment (failed + pending + skipped), stacked on top.</summary>
    public double OtherHeight { get; init; }
    public string ToolTip { get; init; } = string.Empty;
}

/// <summary>
/// Scales the day-wise rows into sparkline bars. Pure: heights are proportional
/// to the busiest day's total, and any day with messages stays visible.
/// </summary>
public static class WhatsAppUsageBars
{
    public static IReadOnlyList<WhatsAppDayBar> Build(
        IEnumerable<WhatsAppDailyRow> days,
        double maxHeight = WhatsAppUsageConstants.SparklineMaxBarHeight,
        double minHeight = WhatsAppUsageConstants.SparklineMinBarHeight)
    {
        var ordered = days.OrderBy(d => d.Date, System.StringComparer.Ordinal).ToList();
        var peak = ordered.Count == 0 ? 0 : ordered.Max(d => d.Total);
        if (peak <= 0) return ordered.Select(d => new WhatsAppDayBar { Date = d.Date, ToolTip = d.DayLabel }).ToList();

        double Scale(int n) => n <= 0 ? 0 : System.Math.Max(minHeight, maxHeight * n / peak);

        return ordered.Select(d =>
        {
            var other = d.Total - d.Sent;
            return new WhatsAppDayBar
            {
                Date = d.Date,
                Sent = d.Sent,
                Failed = d.Failed,
                Total = d.Total,
                SentHeight = Scale(d.Sent),
                OtherHeight = Scale(other),
                ToolTip = string.Format(CultureInfo.InvariantCulture,
                    "{0}\nSent {1} · Failed {2} · Pending {3} · Skipped {4}\nCost ₹{5:0.00##}",
                    d.DayLabel, d.Sent, d.Failed, d.Pending, d.Skipped, d.Cost),
            };
        }).ToList();
    }
}
