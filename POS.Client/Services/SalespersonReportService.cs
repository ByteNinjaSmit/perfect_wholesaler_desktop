using System.Net.Http;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls GET /reports/salesperson/summary with the FY header (via <see cref="ReportHttp.GetWithFyAsync"/>).
/// Only the date range (full-day ISO bounds) and store scope are sent.
/// </summary>
public class SalespersonReportService : ISalespersonReportService
{
    private const string Endpoint = "reports/salesperson/summary";

    private readonly HttpClient _http;

    public SalespersonReportService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static string BuildUrl(ReportQuery q)
    {
        var sb = new StringBuilder(Endpoint).Append('?');
        if (q.From.HasValue) sb.Append($"from={q.From.Value:yyyy-MM-dd}T00:00:00.000&");
        if (q.To.HasValue) sb.Append($"to={q.To.Value:yyyy-MM-dd}T23:59:59.999&");
        if (!string.IsNullOrWhiteSpace(q.StoreId)) sb.Append($"storeId={Uri.EscapeDataString(q.StoreId)}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<SalespersonSummary> GetSummaryAsync(ReportQuery query)
    {
        var resp = await _http.GetWithFyAsync<ApiResponse<SalespersonSummary>>(BuildUrl(query), query.FinancialYearId);
        return resp?.Data ?? new SalespersonSummary();
    }
}
