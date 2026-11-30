using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls GET /reports/gst/reconciliation with the FY header. Unlike the list reports it
/// surfaces the server's error message (e.g. "Date range must not exceed 366 days")
/// instead of silently returning an empty result.
/// </summary>
public sealed class GstReconciliationService : IGstReconciliationService
{
    private const string Endpoint = "reports/gst/reconciliation";
    private const string StartOfDay = "T00:00:00.000";
    private const string EndOfDay = "T23:59:59.999";
    private const string FallbackError = "Could not load the GST reconciliation.";

    private readonly HttpClient _http;

    public GstReconciliationService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static string BuildUrl(ReportQuery q)
    {
        var sb = new StringBuilder(Endpoint).Append('?');
        if (q.From.HasValue) sb.Append($"from={q.From.Value:yyyy-MM-dd}{StartOfDay}&");
        if (q.To.HasValue) sb.Append($"to={q.To.Value:yyyy-MM-dd}{EndOfDay}&");
        if (!string.IsNullOrWhiteSpace(q.StoreId)) sb.Append($"storeId={Uri.EscapeDataString(q.StoreId)}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<GstReconciliationReport> GetReconciliationAsync(ReportQuery query)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, BuildUrl(query));
        if (!string.IsNullOrWhiteSpace(query.FinancialYearId))
            req.Headers.TryAddWithoutValidation(ReportHttp.FinancialYearHeader, query.FinancialYearId);

        using var resp = await _http.SendAsync(req);
        ApiResponse<GstReconciliationReport>? body = null;
        try { body = await resp.Content.ReadFromJsonAsync<ApiResponse<GstReconciliationReport>>(); }
        catch (System.Text.Json.JsonException) { /* non-JSON error page — fall back to the generic text */ }

        if (!resp.IsSuccessStatusCode || body is null || !body.Success)
        {
            var message = body?.Message;
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(message) ? FallbackError : message);
        }
        return body.Data ?? new GstReconciliationReport();
    }
}
