using System.Net.Http;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls <c>/whatsapp/usage/summary</c> with the FY header (via
/// <see cref="ReportHttp.GetWithFyAsync"/>). Only date range + scope + store are
/// sent — the template catalogue, delivery-status counts and derived spend are
/// all assembled server-side.
/// </summary>
public class WhatsAppUsageService : IWhatsAppUsageService
{
    private readonly HttpClient _http;

    public WhatsAppUsageService(IHttpClientFactory factory)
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

    public async Task<WhatsAppUsageSummary> GetSummaryAsync(ReportQuery query)
    {
        var url = BuildUrl("whatsapp/usage/summary", query);
        var resp = await _http.GetWithFyAsync<ApiResponse<WhatsAppUsageSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new WhatsAppUsageSummary();
    }
}
