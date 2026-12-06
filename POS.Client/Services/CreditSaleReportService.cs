using System.Globalization;
using System.Net.Http;
using System.Text;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>Calls GET /reports/credit-sales with the FY header (via <see cref="ReportHttp.GetWithFyAsync"/>).</summary>
public class CreditSaleReportService : ICreditSaleReportService
{
    private readonly HttpClient _http;

    public CreditSaleReportService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    internal static string BuildUrl(ReportQuery q, string status)
    {
        var sb = new StringBuilder(CreditReportConstants.Endpoint).Append('?');
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) sb.Append(key).Append('=').Append(Uri.EscapeDataString(value.Trim())).Append('&');
        }
        Add("dateFrom", q.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add("dateTo", q.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add("scope", q.Scope);
        Add("storeId", q.StoreId);
        Add("status", status);
        Add("search", q.Search);
        Add("page", q.Page.ToString(CultureInfo.InvariantCulture));
        Add("limit", q.PageSize.ToString(CultureInfo.InvariantCulture));
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<CreditSaleReportResult> GetReportAsync(ReportQuery query, string status)
    {
        var resp = await _http.GetWithFyAsync<ApiResponse<CreditSaleReportResult>>(BuildUrl(query, status), query.FinancialYearId);
        return resp?.Data ?? new CreditSaleReportResult();
    }
}
