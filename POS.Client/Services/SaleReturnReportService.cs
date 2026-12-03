using System.Net.Http;
using System.Text;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>Calls GET /reports/sale-returns with the FY header (via <see cref="ReportHttp.GetWithFyAsync"/>).</summary>
public class SaleReturnReportService : ISaleReturnReportService
{
    private readonly HttpClient _http;

    public SaleReturnReportService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    private static string BuildUrl(ReportQuery q, string view, string? mode, string? settlementType)
    {
        var sb = new StringBuilder(SaleReturnReportConstants.Endpoint).Append('?');
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) sb.Append(key).Append('=').Append(Uri.EscapeDataString(value.Trim())).Append('&');
        }
        Add("dateFrom", q.From?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        Add("dateTo", q.To?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        Add("scope", q.Scope);
        Add("storeId", q.StoreId);
        Add("status", q.Status);
        Add("mode", mode);
        Add("settlementType", settlementType);
        Add("search", q.Search);
        Add("view", view);
        Add("page", q.Page.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Add("limit", q.PageSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<SaleReturnReportResult> GetReportAsync(ReportQuery query, string view, string? mode, string? settlementType)
    {
        var resp = await _http.GetWithFyAsync<ApiResponse<SaleReturnReportResult>>(
            BuildUrl(query, view, mode, settlementType), query.FinancialYearId);
        return resp?.Data ?? new SaleReturnReportResult();
    }
}
