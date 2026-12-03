using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StoreService : IStoreService
{
    private readonly HttpClient _http;

    public StoreService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public Task<List<Store>> GetAllAsync() => GetAllAsync(CancellationToken.None);

    public async Task<List<Store>> GetAllAsync(CancellationToken ct)
    {
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<Store>>("stores?limit=200&isActive=true", ct);
        return resp?.Data ?? new List<Store>();
    }

    public async Task<PagedResponse<Store>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null)
    {
        var url = $"stores?page={page}&limit={pageSize}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search)}";
        if (isActive.HasValue) url += $"&isActive={(isActive.Value ? "true" : "false")}";

        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<Store>>(url);
        if (resp == null) return new PagedResponse<Store>();

        return new PagedResponse<Store>
        {
            Items      = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page       = resp.Pagination.Page,
            PageSize   = resp.Pagination.Limit,
        };
    }

    public async Task<ApiResponse<Store>> CreateAsync(StoreRequest request)
    {
        var httpResp = await _http.PostAsJsonAsync("stores", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Store>>()
               ?? new ApiResponse<Store> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<Store>> UpdateAsync(string id, StoreRequest request)
    {
        var httpResp = await _http.PatchAsJsonAsync($"stores/{id}", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Store>>()
               ?? new ApiResponse<Store> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<Store>> SetActiveAsync(string id, bool isActive)
    {
        var httpResp = await _http.PatchAsJsonAsync($"stores/{id}", new { isActive });
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Store>>()
               ?? new ApiResponse<Store> { Success = false, Message = "No response from server" };
    }
}
