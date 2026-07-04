using System.Net.Http;
using System.Text;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Calls /reports/inventory/* with the FY header. Sends date range + scope + product-set
/// filters (category / stock status / product / barcode / supplier); the server enforces
/// store scope from the token and values every figure with the scope's inventory cost.
/// </summary>
public class InventoryReportService : IInventoryReportService
{
    private readonly HttpClient _http;

    public InventoryReportService(IHttpClientFactory factory)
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
        if (!string.IsNullOrWhiteSpace(q.CategoryId)) sb.Append($"categoryId={Uri.EscapeDataString(q.CategoryId)}&");
        if (!string.IsNullOrWhiteSpace(q.SupplierId)) sb.Append($"supplierId={Uri.EscapeDataString(q.SupplierId)}&");
        if (!string.IsNullOrWhiteSpace(q.StockStatus)) sb.Append($"stockStatus={Uri.EscapeDataString(q.StockStatus)}&");
        if (!string.IsNullOrWhiteSpace(q.ProductId)) sb.Append($"productId={Uri.EscapeDataString(q.ProductId)}&");
        if (!string.IsNullOrWhiteSpace(q.Barcode)) sb.Append($"barcode={Uri.EscapeDataString(q.Barcode)}&");
        if (!string.IsNullOrWhiteSpace(q.Search)) sb.Append($"search={Uri.EscapeDataString(q.Search.Trim())}&");
        return sb.ToString().TrimEnd('&', '?');
    }

    public async Task<InventorySummary> GetSummaryAsync(ReportQuery query)
    {
        var url = BuildUrl("reports/inventory/summary", query);
        var resp = await _http.GetWithFyAsync<ApiResponse<InventorySummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new InventorySummary();
    }

    public async Task<List<InventoryProductRow>> GetByProductAsync(ReportQuery query)
    {
        var url = BuildUrl("reports/inventory/by-product", query);
        var resp = await _http.GetWithFyAsync<ApiResponse<List<InventoryProductRow>>>(url, query.FinancialYearId);
        return resp?.Data ?? new List<InventoryProductRow>();
    }
}
