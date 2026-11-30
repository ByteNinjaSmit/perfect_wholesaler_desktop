using System.Net.Http;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls GET /reports/inventory/reorder. Stock is a point-in-time figure, so only the
/// optional store scope is sent (no date range, no financial-year header).
/// </summary>
public class ReorderAlertService : IReorderAlertService
{
    private const string Endpoint = "reports/inventory/reorder";

    private readonly HttpClient _http;

    public ReorderAlertService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static string BuildUrl(ReportQuery q)
    {
        var sb = new StringBuilder(Endpoint).Append('?');
        if (!string.IsNullOrWhiteSpace(q.StoreId)) sb.Append($"storeId={Uri.EscapeDataString(q.StoreId)}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<ReorderAlertSummary> GetAlertsAsync(ReportQuery query)
    {
        var resp = await _http.GetWithFyAsync<ApiResponse<ReorderAlertSummary>>(BuildUrl(query), null);
        return resp?.Data ?? new ReorderAlertSummary();
    }
}
