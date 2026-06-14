using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class InventoryService : IInventoryService
{
    private readonly HttpClient _http;

    public InventoryService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<StockItem>> GetStockAsync(string? search = null)
    {
        var url = "inventory/stock";
        if (!string.IsNullOrEmpty(search)) url += $"?search={Uri.EscapeDataString(search)}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<StockItem>>>(url);
        return resp?.Data ?? new List<StockItem>();
    }

    public async Task<DashboardStats> GetDashboardStatsAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<DashboardStats>>("dashboard/stats");
        return resp?.Data ?? new DashboardStats();
    }

    public async Task<int> GetStockByProductIdAsync(int productId)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<int>>($"inventory/stock/{productId}");
        return resp?.Data ?? 0;
    }

    public async Task<PagedResponse<InventoryItem>> GetInventoryAsync(
        string? storeId = null,
        bool warehouse = false,
        string? search = null,
        string? stockFilter = null,
        int page = 1,
        int limit = 30)
    {
        var query = new List<string>
        {
            $"page={page}",
            $"limit={limit}",
        };

        if (warehouse)
            query.Add("warehouse=true");
        else if (!string.IsNullOrWhiteSpace(storeId))
            query.Add($"storeId={Uri.EscapeDataString(storeId)}");

        if (!string.IsNullOrWhiteSpace(search))
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        if (stockFilter is "low" or "out")
            query.Add($"stockFilter={stockFilter}");

        var url = $"inventory?{string.Join("&", query)}";
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<InventoryItem>>(url);

        return new PagedResponse<InventoryItem>
        {
            Items      = resp?.Data ?? new List<InventoryItem>(),
            TotalCount = resp?.Pagination.Total ?? 0,
            Page       = resp?.Pagination.Page ?? page,
            PageSize   = resp?.Pagination.Limit ?? limit,
        };
    }
}
