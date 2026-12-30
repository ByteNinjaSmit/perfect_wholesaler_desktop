using System.Net.Http;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls /reports/profit/* with the FY header (via <see cref="ReportHttp.GetWithFyAsync"/>).
/// Only date range + store scope are sent — the server ignores list-report filters
/// (status / bill type / payment) for profit and derives every figure from the
/// historical batch costs already stored on each sold line.
/// </summary>
public class ProfitReportService : IProfitReportService
{
    private readonly HttpClient _http;

    public ProfitReportService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static string BuildUrl(string baseUrl, ReportQuery q)
    {
        var sb = new StringBuilder(baseUrl).Append('?');
        if (q.From.HasValue) sb.Append($"dateFrom={q.From.Value:yyyy-MM-dd}&");
        if (q.To.HasValue) sb.Append($"dateTo={q.To.Value:yyyy-MM-dd}&");
        if (!string.IsNullOrWhiteSpace(q.StoreId)) sb.Append($"storeId={Uri.EscapeDataString(q.StoreId)}&");
        // Without it the server reports the whole company whatever the picker says.
        if (!string.IsNullOrWhiteSpace(q.Scope)) sb.Append($"scope={Uri.EscapeDataString(q.Scope)}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<ProfitSummary> GetSummaryAsync(ReportQuery query)
    {
        var url = BuildUrl("reports/profit/summary", query);
        var resp = await _http.GetWithFyAsync<ApiResponse<ProfitSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new ProfitSummary();
    }

    public async Task<List<ProfitProductRow>> GetByProductAsync(ReportQuery query)
    {
        var url = BuildUrl("reports/profit/by-product", query);
        var resp = await _http.GetWithFyAsync<ApiResponse<List<ProfitProductRow>>>(url, query.FinancialYearId);
        return resp?.Data ?? new List<ProfitProductRow>();
    }
}
