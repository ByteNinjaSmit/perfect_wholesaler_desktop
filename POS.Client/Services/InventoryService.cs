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
}
