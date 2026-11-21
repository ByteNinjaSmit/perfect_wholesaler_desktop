using POS.Client.DTOs;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Client for the ERP GST returns API (/reports/gst).
/// </summary>
public interface IGstReportService
{
    Task<List<GstPeriodItem>> GetPeriodsAsync(string? fy = null);
    Task<GstSummaryResponse?> GetSummaryAsync(GstQuery query);
    Task<PaginatedApiResponse<T>?> GetTableAsync<T>(string table, GstQuery query, int page, int limit);
    Task<PaginatedApiResponse<HsnRow>?> GetHsnAsync(string kind, GstQuery query, int page, int limit);
    Task<Gstr3bReport?> GetGstr3bAsync(GstQuery query);
    Task<EwayCandidatesResponse?> GetEwayCandidatesAsync(GstQuery query, decimal? minValue, int page, int limit);
    Task<GstWarningsResponse?> GetWarningsAsync(GstQuery query, string? severity, int page, int limit);
    Task<(bool Success, string Message, string? Content, string? FileName)> DownloadGstr1JsonAsync(GstQuery query, bool force = false);
    Task<(bool Success, string Message, string? Content, string? FileName)> DownloadEwayJsonAsync(GstQuery query, List<string> invoiceIds, EwayTransportDefaults defaults);
}
