using System.Net.Http;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls <c>/whatsapp/usage/summary</c> and <c>/whatsapp/usage/messages</c> with the
/// FY header (via <see cref="ReportHttp.GetWithFyAsync"/>). Only the filters are
/// sent; the catalogue, day-wise tallies, derived cost and message rows are all
/// assembled (and store-scoped) server-side.
/// </summary>
public class WhatsAppUsageService : IWhatsAppUsageService
{
    private readonly HttpClient _http;

    public WhatsAppUsageService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<WhatsAppUsageSummary> GetSummaryAsync(ReportQuery query)
    {
        var url = WhatsAppUsageQuery.SummaryUrl(query);
        var resp = await _http.GetWithFyAsync<ApiResponse<WhatsAppUsageSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new WhatsAppUsageSummary();
    }

    public async Task<PagedResponse<WhatsAppMessageRow>> GetMessagesAsync(ReportQuery query, WhatsAppMessageFilter filter)
    {
        var url = WhatsAppUsageQuery.MessagesUrl(query, filter);
        var resp = await _http.GetWithFyAsync<PaginatedApiResponse<WhatsAppMessageRow>>(url, query.FinancialYearId);
        if (resp == null) return new PagedResponse<WhatsAppMessageRow> { Page = 1, PageSize = query.PageSize };

        return new PagedResponse<WhatsAppMessageRow>
        {
            Items = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page = resp.Pagination.Page,
            PageSize = resp.Pagination.Limit == 0 ? query.PageSize : resp.Pagination.Limit,
        };
    }
}
