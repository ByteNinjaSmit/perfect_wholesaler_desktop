using System.Collections.Generic;
using System.Globalization;
using POS.Client.Constants;
using POS.Client.DTOs;

namespace POS.Client.Helpers;

/// <summary>Messages-list filters that apply to the list only (not to the KPI / day-wise figures).</summary>
public sealed class WhatsAppMessageFilter
{
    /// <summary>Message type (<see cref="WhatsAppUsageConstants"/>.Type*); empty = all templates.</summary>
    public string? Type { get; init; }
    /// <summary>Unified status; empty = all.</summary>
    public string? Status { get; init; }
    /// <summary>Mobile / bill no / name fragment.</summary>
    public string? Search { get; init; }
}

/// <summary>
/// Builds the usage endpoints' query strings from the shared report filter state.
/// Pure (no I/O) so the parameter mapping is unit-testable.
/// </summary>
public static class WhatsAppUsageQuery
{
    private static Dictionary<string, object?> CommonFilters(ReportQuery q) => new()
    {
        ["dateFrom"] = q.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ["dateTo"] = q.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ["scope"] = q.Scope,
        ["storeId"] = q.StoreId,
    };

    public static string SummaryUrl(ReportQuery q) =>
        HttpQuery.Build(WhatsAppUsageConstants.SummaryPath, CommonFilters(q));

    public static string MessagesUrl(ReportQuery q, WhatsAppMessageFilter f)
    {
        var p = CommonFilters(q);
        p["type"] = f.Type;
        p["status"] = f.Status;
        p["search"] = string.IsNullOrWhiteSpace(f.Search) ? null : f.Search.Trim();
        p["page"] = q.Page < 1 ? 1 : q.Page;
        p["limit"] = System.Math.Clamp(q.PageSize < 1 ? 50 : q.PageSize, 1, WhatsAppUsageConstants.MaxMessagesPageSize);
        return HttpQuery.Build(WhatsAppUsageConstants.MessagesPath, p);
    }
}
