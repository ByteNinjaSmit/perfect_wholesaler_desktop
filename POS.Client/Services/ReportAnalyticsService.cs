using System.Net.Http;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls /reports/{product-sales,product-purchase,transfers,franchise} with the FY
/// header (via <see cref="ReportHttp.GetWithFyAsync"/>). Sends date range + scope +
/// store + search; the server derives every figure from historical batch costs.
/// </summary>
public class ReportAnalyticsService : IReportAnalyticsService
{
    private readonly HttpClient _http;

    public ReportAnalyticsService(IHttpClientFactory factory)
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
        if (!string.IsNullOrWhiteSpace(q.Search)) sb.Append($"search={Uri.EscapeDataString(q.Search.Trim())}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    private async Task<List<T>> GetListAsync<T>(string endpoint, ReportQuery q)
    {
        var url = BuildUrl(endpoint, q);
        var resp = await _http.GetWithFyAsync<ApiResponse<List<T>>>(url, q.FinancialYearId);
        return resp?.Data ?? new List<T>();
    }

    public Task<List<ProductSalesRow>> GetProductSalesAsync(ReportQuery query)
        => GetListAsync<ProductSalesRow>("reports/product-sales", query);

    public Task<List<ProductPurchaseRow>> GetProductPurchaseAsync(ReportQuery query)
        => GetListAsync<ProductPurchaseRow>("reports/product-purchase", query);

    public Task<List<TransferReportRow>> GetTransfersAsync(ReportQuery query)
        => GetListAsync<TransferReportRow>("reports/transfers", query);

    public Task<List<FranchiseReportRow>> GetFranchiseAsync(ReportQuery query)
        => GetListAsync<FranchiseReportRow>("reports/franchise", query);
}
