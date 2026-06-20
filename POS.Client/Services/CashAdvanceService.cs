using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class CashAdvanceService : ICashAdvanceService
{
    private readonly HttpClient _http;

    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public CashAdvanceService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public async Task<PagedResponse<CashAdvance>> GetPagedAsync(int page = 1, int pageSize = 30,
        string? status = null, string? counterpartyType = null, string? counterpartyId = null,
        string? startDate = null, string? endDate = null, string? storeId = null)
    {
        var url = HttpQuery.Build("cash-advances", new()
        {
            ["page"] = page, ["limit"] = pageSize,
            ["status"] = status, ["counterpartyType"] = counterpartyType, ["counterpartyId"] = counterpartyId,
            ["startDate"] = startDate, ["endDate"] = endDate, ["storeId"] = storeId,
        });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<CashAdvance>>(url);
        if (resp == null) return new PagedResponse<CashAdvance>();
        return new PagedResponse<CashAdvance>
        {
            Items = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page = resp.Pagination.Page,
            PageSize = resp.Pagination.Limit == 0 ? 1 : resp.Pagination.Limit,
        };
    }

    public async Task<AdvanceStats?> GetStatsAsync(string? storeId = null)
    {
        var url = HttpQuery.Build("cash-advances/stats", new() { ["storeId"] = storeId });
        var resp = await _http.GetFromJsonAsync<ApiResponse<AdvanceStats>>(url);
        return resp?.Data;
    }

    public async Task<ApiResponse<CashAdvance>> CreateAsync(CreateAdvanceRequest request)
    {
        var resp = await _http.PostAsJsonAsync("cash-advances", request, WriteOpts);
        return await ReadAsync<CashAdvance>(resp);
    }

    public async Task<ApiResponse<CashAdvance>> RepayAsync(string id, RepayAdvanceRequest request)
    {
        var resp = await _http.PostAsJsonAsync($"cash-advances/{id}/repay", request, WriteOpts);
        return await ReadAsync<CashAdvance>(resp);
    }

    public async Task<ApiResponse<CashAdvance>> CancelAsync(string id)
    {
        var resp = await _http.PatchAsync($"cash-advances/{id}/cancel", null);
        return await ReadAsync<CashAdvance>(resp);
    }

    private static async Task<ApiResponse<T>> ReadAsync<T>(HttpResponseMessage resp)
    {
        var result = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        if (result == null) return new ApiResponse<T> { Success = false, Message = "No response from server" };
        result.StatusCode = (int)resp.StatusCode;
        return result;
    }
}
