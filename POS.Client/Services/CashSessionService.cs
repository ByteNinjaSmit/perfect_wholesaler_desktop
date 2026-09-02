using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class CashSessionService : ICashSessionService
{
    private readonly HttpClient _http;

    public CashSessionService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<CashSession?> GetActiveAsync(string? storeId = null)
    {
        var url = HttpQuery.Build("cash-sessions/active", new Dictionary<string, object?> { ["storeId"] = storeId });
        var resp = await _http.GetFromJsonAsync<ApiResponse<CashSession>>(url);
        return resp?.Data;
    }

    public async Task<CashSession?> GetTodayAsync(string? storeId = null)
    {
        var url = HttpQuery.Build("cash-sessions/today", new Dictionary<string, object?> { ["storeId"] = storeId });
        var resp = await _http.GetFromJsonAsync<ApiResponse<CashSession>>(url);
        return resp?.Data;
    }

    public async Task<CashSession?> OpenAsync(OpenSessionRequest request)
    {
        var resp = await _http.PostAsJsonAsync("cash-sessions", request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<CashSession>>();
        return parsed?.Data;
    }

    public async Task<PagedResponse<CashSession>> ListAsync(
        string? storeId = null, string? status = null, int page = 1, int limit = 30)
    {
        var url = HttpQuery.Build("cash-sessions", new Dictionary<string, object?>
        {
            ["page"] = page,
            ["limit"] = limit,
            ["storeId"] = storeId,
            ["status"] = status,
        });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<CashSession>>(url);
        return new PagedResponse<CashSession>
        {
            Items = resp?.Data ?? new List<CashSession>(),
            TotalCount = resp?.Pagination.Total ?? 0,
            Page = resp?.Pagination.Page ?? page,
            PageSize = resp?.Pagination.Limit ?? limit,
        };
    }

    public async Task<CashSession?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<CashSession>>(
            $"cash-sessions/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<SessionPreview?> PreviewAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SessionPreview>>(
            $"cash-sessions/{Uri.EscapeDataString(id)}/preview");
        return resp?.Data;
    }

    public async Task<CashSession?> CloseAsync(string id, CloseSessionRequest request)
    {
        var resp = await _http.PatchAsJsonAsync($"cash-sessions/{Uri.EscapeDataString(id)}/close", request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<CashSession>>();
        return parsed?.Data;
    }
}
