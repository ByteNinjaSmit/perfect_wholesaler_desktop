using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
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
public class ReportAnalyticsService : IReportAnalyticsService, IProductReportService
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
        if (!string.IsNullOrWhiteSpace(q.PaymentStatus)) sb.Append($"paymentStatus={Uri.EscapeDataString(q.PaymentStatus)}&");
        if (!string.IsNullOrWhiteSpace(q.Source)) sb.Append($"source={Uri.EscapeDataString(q.Source)}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    private async Task<List<T>> GetListAsync<T>(string endpoint, ReportQuery q)
    {
        var url = BuildUrl(endpoint, q);
        var resp = await _http.GetWithFyAsync<ApiResponse<List<T>>>(url, q.FinancialYearId);
        return resp?.Data ?? new List<T>();
    }

    // The product reports never read a refusal as "nothing sold / bought": a failure throws.
    private Task<T> GetDataAsync<T>(string endpoint, ReportQuery q) where T : class =>
        _http.GetDataWithFyAsync<T>(BuildUrl(endpoint, q), q.FinancialYearId);

    public Task<List<ProductSalesRow>> GetProductSalesAsync(ReportQuery query)
        => GetDataAsync<List<ProductSalesRow>>("reports/product-sales", query);

    public Task<List<ProductPurchaseRow>> GetProductPurchaseAsync(ReportQuery query)
        => GetDataAsync<List<ProductPurchaseRow>>("reports/product-purchase", query);

    public Task<ProductDetail> GetSalesDetailAsync(string productId, ReportQuery query)
        => GetDataAsync<ProductDetail>($"reports/product-sales/{Uri.EscapeDataString(productId)}", query);

    public Task<ProductDetail> GetPurchaseDetailAsync(string productId, ReportQuery query)
        => GetDataAsync<ProductDetail>($"reports/product-purchase/{Uri.EscapeDataString(productId)}", query);

    public async Task<ProductPurchaseSummary?> GetPurchaseSummaryAsync(ReportQuery query)
    {
        try
        {
            return await GetDataAsync<ProductPurchaseSummary>("reports/product-purchase/summary", query);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task<List<TransferReportRow>> GetTransfersAsync(ReportQuery query)
        => GetListAsync<TransferReportRow>("reports/transfers", query);

    /// <summary>
    /// Unlike the other analytics lists, a server / permission error is THROWN here: reading it as "no franchises" is
    /// exactly how this report once showed an empty grid next to a Franchise Sale List full of bills.
    /// </summary>
    public async Task<List<FranchiseReportRow>> GetFranchiseAsync(ReportQuery query)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, BuildUrl("reports/franchise", query));
        if (!string.IsNullOrWhiteSpace(query.FinancialYearId))
            req.Headers.TryAddWithoutValidation(ReportHttp.FinancialYearHeader, query.FinancialYearId);
        using var resp = await _http.SendAsync(req);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<List<FranchiseReportRow>>>();
        return parsed?.Data ?? new List<FranchiseReportRow>();
    }
}
