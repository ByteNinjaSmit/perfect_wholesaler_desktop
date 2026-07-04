using System.Net.Http;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls /reports/day-book/summary with the FY header (via <see cref="ReportHttp.GetWithFyAsync"/>).
/// Only date range + scope + store are sent — every figure is derived server-side
/// from the existing transactional stores (sales, cash-bank ledger, payments,
/// expenses, other income).
/// </summary>
public class DayBookReportService : IDayBookReportService
{
    private readonly HttpClient _http;

    public DayBookReportService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static string BuildUrl(string baseUrl, ReportQuery q)
    {
        var sb = new StringBuilder(baseUrl).Append('?');
        if (q.From.HasValue) sb.Append($"dateFrom={q.From.Value:yyyy-MM-dd}&");
        if (q.To.HasValue) sb.Append($"dateTo={q.To.Value:yyyy-MM-dd}&");
        if (!string.IsNullOrWhiteSpace(q.Scope)) sb.Append($"scope={Uri.EscapeDataString(q.Scope)}&");
        if (!string.IsNullOrWhiteSpace(q.StoreId)) sb.Append($"storeId={Uri.EscapeDataString(q.StoreId)}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<DayBookSummary> GetSummaryAsync(ReportQuery query)
    {
        var url = BuildUrl("reports/day-book/summary", query);
        var resp = await _http.GetWithFyAsync<ApiResponse<DayBookSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new DayBookSummary();
    }
}
