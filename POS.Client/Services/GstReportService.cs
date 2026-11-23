using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>Client for the GST returns and filing exports API (/reports/gst).</summary>
public sealed class GstReportService : IGstReportService
{
    private readonly HttpClient _http;

    public GstReportService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static Dictionary<string, object?> BaseParams(GstQuery q)
    {
        var d = new Dictionary<string, object?>
        {
            ["periodType"] = q.PeriodType,
            ["period"] = q.Period,
            ["gstinScope"] = q.GstinScope,
        };
        if (!string.IsNullOrWhiteSpace(q.StoreId)) d["storeId"] = q.StoreId;
        return d;
    }

    public async Task<List<GstPeriodItem>> GetPeriodsAsync(string? fy = null)
    {
        var dict = new Dictionary<string, object?>();
        if (!string.IsNullOrWhiteSpace(fy)) dict["fy"] = fy;
        var url = HttpQuery.Build("reports/gst/periods", dict);
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<GstPeriodItem>>>(url);
        return resp?.Data ?? new List<GstPeriodItem>();
    }

    public async Task<GstSummaryResponse?> GetSummaryAsync(GstQuery query)
    {
        var url = HttpQuery.Build("reports/gst/gstr1/summary", BaseParams(query));
        var resp = await _http.GetFromJsonAsync<ApiResponse<GstSummaryResponse>>(url);
        return resp?.Data;
    }

    public async Task<PaginatedApiResponse<T>?> GetTableAsync<T>(string table, GstQuery query, int page, int limit)
    {
        var dict = BaseParams(query);
        dict["page"] = page;
        dict["limit"] = GstApiLimits.ClampLimit(limit);
        var url = HttpQuery.Build($"reports/gst/gstr1/{Uri.EscapeDataString(table)}", dict);
        return await _http.GetFromJsonAsync<PaginatedApiResponse<T>>(url);
    }

    public async Task<PaginatedApiResponse<HsnRow>?> GetHsnAsync(string kind, GstQuery query, int page, int limit)
    {
        var dict = BaseParams(query);
        dict["kind"] = kind;
        dict["page"] = page;
        dict["limit"] = GstApiLimits.ClampLimit(limit);
        var url = HttpQuery.Build("reports/gst/hsn", dict);
        return await _http.GetFromJsonAsync<PaginatedApiResponse<HsnRow>>(url);
    }

    public async Task<Gstr3bReport?> GetGstr3bAsync(GstQuery query)
    {
        var url = HttpQuery.Build("reports/gst/gstr3b", BaseParams(query));
        var resp = await _http.GetFromJsonAsync<ApiResponse<Gstr3bReport>>(url);
        return resp?.Data;
    }

    public async Task<EwayCandidatesResponse?> GetEwayCandidatesAsync(GstQuery query, decimal? minValue, int page, int limit)
    {
        var dict = BaseParams(query);
        if (minValue.HasValue && minValue.Value > 0) dict["minValue"] = minValue.Value;
        dict["page"] = page;
        dict["limit"] = GstApiLimits.ClampLimit(limit);
        var url = HttpQuery.Build("reports/gst/eway", dict);
        return await _http.GetFromJsonAsync<EwayCandidatesResponse>(url);
    }

    public async Task<GstWarningsResponse?> GetWarningsAsync(GstQuery query, string? severity, int page, int limit)
    {
        var dict = BaseParams(query);
        if (!string.IsNullOrWhiteSpace(severity) && severity != "all") dict["severity"] = severity;
        dict["page"] = page;
        dict["limit"] = GstApiLimits.ClampLimit(limit);
        var url = HttpQuery.Build("reports/gst/warnings", dict);
        return await _http.GetFromJsonAsync<GstWarningsResponse>(url);
    }

    public async Task<(bool Success, string Message, string? Content, string? FileName)> DownloadGstr1JsonAsync(GstQuery query, bool force = false)
    {
        var dict = BaseParams(query);
        if (force) dict["force"] = true;
        var url = HttpQuery.Build("reports/gst/gstr1/json", dict);

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await _http.SendAsync(req);

        if (!resp.IsSuccessStatusCode)
        {
            var msg = $"Download failed (HTTP {(int)resp.StatusCode})";
            try
            {
                var err = await resp.Content.ReadFromJsonAsync<ApiResponse<object>>();
                if (!string.IsNullOrWhiteSpace(err?.Message)) msg = err.Message;
            }
            catch { /* non-JSON response */ }
            return (false, msg, null, null);
        }

        var json = await resp.Content.ReadAsStringAsync();
        var fileName = resp.Content.Headers.ContentDisposition?.FileName?.Trim('"');
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"GSTR1_{query.Period}.json";
        }
        return (true, "OK", json, fileName);
    }

    public async Task<(bool Success, string Message, string? Content, string? FileName)> DownloadEwayJsonAsync(
        GstQuery query,
        List<string> invoiceIds,
        EwayTransportDefaults defaults)
    {
        var url = HttpQuery.Build("reports/gst/eway/json", BaseParams(query));
        var body = new EwayJsonRequestBody
        {
            InvoiceIds = invoiceIds,
            Defaults = defaults,
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body),
        };
        using var resp = await _http.SendAsync(req);

        if (!resp.IsSuccessStatusCode)
        {
            var msg = $"E-way download failed (HTTP {(int)resp.StatusCode})";
            try
            {
                var err = await resp.Content.ReadFromJsonAsync<ApiResponse<object>>();
                if (!string.IsNullOrWhiteSpace(err?.Message)) msg = err.Message;
            }
            catch { /* non-JSON response */ }
            return (false, msg, null, null);
        }

        var json = await resp.Content.ReadAsStringAsync();
        var fileName = resp.Content.Headers.ContentDisposition?.FileName?.Trim('"');
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"EWB_{DateTime.Now:yyyyMMdd-HHmm}.json";
        }
        return (true, "OK", json, fileName);
    }
}
