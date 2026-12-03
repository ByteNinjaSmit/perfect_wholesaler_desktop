using System.Globalization;
using System.Net.Http;
using System.Text;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>Calls GET /reports/customer-contacts with the FY header (via <see cref="ReportHttp.GetWithFyAsync"/>).</summary>
public class CustomerContactsReportService : ICustomerContactsReportService
{
    private readonly HttpClient _http;

    public CustomerContactsReportService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    /// <summary>Query string for one page: date range, scope / store, search, paging. Unset values are omitted.</summary>
    public static string BuildUrl(ReportQuery q)
    {
        var sb = new StringBuilder(CustomerContactsConstants.Endpoint).Append('?');
        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) sb.Append(key).Append('=').Append(Uri.EscapeDataString(value.Trim())).Append('&');
        }
        Add("dateFrom", q.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add("dateTo", q.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add("scope", q.Scope);
        Add("storeId", q.StoreId);
        Add("search", q.Search);
        Add("page", q.Page.ToString(CultureInfo.InvariantCulture));
        Add("limit", q.PageSize.ToString(CultureInfo.InvariantCulture));
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<CustomerContactsResult> GetContactsAsync(ReportQuery query)
    {
        var resp = await _http.GetWithFyAsync<ApiResponse<CustomerContactsResult>>(BuildUrl(query), query.FinancialYearId);
        return resp?.Data ?? new CustomerContactsResult();
    }
}
