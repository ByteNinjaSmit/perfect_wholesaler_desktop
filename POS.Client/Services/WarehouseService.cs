using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class WarehouseService : IWarehouseService
{
    private readonly HttpClient _http;

    public WarehouseService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public Task<Warehouse?> GetAsync() => GetAsync(CancellationToken.None);

    public async Task<Warehouse?> GetAsync(CancellationToken ct)
    {
        // No warehouse yet → server returns 404; surface as null so the UI
        // can switch to "create" mode rather than erroring.
        var httpResp = await _http.GetAsync("warehouse", ct);
        if (httpResp.StatusCode == HttpStatusCode.NotFound) return null;

        var resp = await httpResp.Content.ReadFromJsonAsync<ApiResponse<Warehouse>>(ct);
        return resp?.Data;
    }

    public async Task<ApiResponse<Warehouse>> CreateAsync(WarehouseRequest request)
    {
        var httpResp = await _http.PostAsJsonAsync("warehouse", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Warehouse>>()
               ?? new ApiResponse<Warehouse> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<Warehouse>> UpdateAsync(WarehouseRequest request)
    {
        var httpResp = await _http.PatchAsJsonAsync("warehouse", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Warehouse>>()
               ?? new ApiResponse<Warehouse> { Success = false, Message = "No response from server" };
    }
}
