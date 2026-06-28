using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class DeadStockService : IDeadStockService
{
    private readonly HttpClient _http;

    public DeadStockService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<DeadStockOverview> GetOverviewAsync(string? storeId = null)
    {
        var url = HttpQuery.Build("dead-stock-inventory/overview",
            new Dictionary<string, object?> { ["storeId"] = storeId });
        var resp = await _http.GetFromJsonAsync<ApiResponse<DeadStockOverview>>(url);
        return resp?.Data ?? new DeadStockOverview();
    }

    public async Task<PagedResponse<DeadStockEntry>> GetEntriesAsync(
        string? locationType = null,
        string? storeId = null,
        bool warehouse = false,
        string? status = null,
        string? reason = null,
        string? search = null,
        int page = 1,
        int limit = 30)
    {
        var query = new Dictionary<string, object?>
        {
            ["page"] = page,
            ["limit"] = limit,
            ["status"] = status,
            ["reason"] = reason,
            ["search"] = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
        };

        // Location scope (super admin only — backend pins store users to their store).
        if (warehouse)
        {
            query["locationType"] = DeadStockEnums.LocationWarehouse;
        }
        else if (!string.IsNullOrWhiteSpace(storeId))
        {
            query["locationType"] = DeadStockEnums.LocationStore;
            query["storeId"] = storeId;
        }
        else if (!string.IsNullOrWhiteSpace(locationType))
        {
            query["locationType"] = locationType;
        }

        var url = HttpQuery.Build("dead-stock-inventory", query);
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<DeadStockEntry>>(url);

        return new PagedResponse<DeadStockEntry>
        {
            Items = resp?.Data ?? new List<DeadStockEntry>(),
            TotalCount = resp?.Pagination.Total ?? 0,
            Page = resp?.Pagination.Page ?? page,
            PageSize = resp?.Pagination.Limit ?? limit,
        };
    }

    public async Task<DeadStockDetail?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<DeadStockDetail>>(
            $"dead-stock-inventory/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<DeadStockEntry?> CreateAsync(CreateDeadStockRequest request)
    {
        var resp = await _http.PostAsJsonAsync("dead-stock-inventory", request);
        await EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<DeadStockEntry>>();
        return parsed?.Data;
    }

    public async Task UpdateStatusAsync(string id, UpdateDeadStockStatusRequest request)
    {
        var resp = await _http.PatchAsJsonAsync(
            $"dead-stock-inventory/{Uri.EscapeDataString(id)}/status", request);
        await EnsureSuccessAsync(resp);
    }

    public async Task AdjustQuantityAsync(string id, AdjustDeadStockQtyRequest request)
    {
        var resp = await _http.PatchAsJsonAsync(
            $"dead-stock-inventory/{Uri.EscapeDataString(id)}/quantity", request);
        await EnsureSuccessAsync(resp);
    }

    public async Task MoveAsync(string id, MoveDeadStockRequest request)
    {
        var resp = await _http.PatchAsJsonAsync(
            $"dead-stock-inventory/{Uri.EscapeDataString(id)}/move", request);
        await EnsureSuccessAsync(resp);
    }

    public async Task DeleteAsync(string id)
    {
        var resp = await _http.DeleteAsync($"dead-stock-inventory/{Uri.EscapeDataString(id)}");
        await EnsureSuccessAsync(resp);
    }

    // Surface the backend's message on any non-2xx so the VM can show it verbatim.
    private static async Task EnsureSuccessAsync(HttpResponseMessage resp)
    {
        if (resp.IsSuccessStatusCode) return;

        var raw = await resp.Content.ReadAsStringAsync();
        var message = $"Server returned {(int)resp.StatusCode}.";
        try
        {
            var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
            if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
        }
        catch { /* non-JSON body — keep generic message */ }

        throw new HttpRequestException(message);
    }
}
