using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StaffIncentiveService : IStaffIncentiveService
{
    private readonly HttpClient _http;

    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public StaffIncentiveService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public async Task<PagedResponse<StaffIncentive>> GetPagedAsync(int page = 1, int pageSize = 30,
        string? staffId = null, string? month = null, bool? settled = null, string? storeId = null)
    {
        var url = HttpQuery.Build("staff-incentive", new()
        {
            ["page"] = page, ["limit"] = pageSize,
            ["staffId"] = staffId, ["month"] = month, ["storeId"] = storeId,
            ["settled"] = settled.HasValue ? (settled.Value ? "true" : "false") : null,
        });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<StaffIncentive>>(url);
        if (resp == null) return new PagedResponse<StaffIncentive>();
        return new PagedResponse<StaffIncentive>
        {
            Items = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page = resp.Pagination.Page,
            PageSize = resp.Pagination.Limit == 0 ? 1 : resp.Pagination.Limit,
        };
    }

    public async Task<ApiResponse<StaffIncentive>> UpsertAsync(UpsertIncentiveRequest request)
    {
        var resp = await _http.PostAsJsonAsync("staff-incentive", request, WriteOpts);
        return await ReadAsync<StaffIncentive>(resp);
    }

    public async Task<ApiResponse<StaffIncentive>> SettleAsync(string id)
    {
        var resp = await _http.PostAsync($"staff-incentive/{id}/settle", null);
        return await ReadAsync<StaffIncentive>(resp);
    }

    public async Task<SalesAchievementResult?> GetAchievementAsync(string staffId, string month)
    {
        if (string.IsNullOrWhiteSpace(staffId) || string.IsNullOrWhiteSpace(month)) return null;
        var url = HttpQuery.Build("staff-incentive/achievement", new()
        {
            ["staffId"] = staffId, ["month"] = month,
        });
        try
        {
            var resp = await _http.GetFromJsonAsync<ApiResponse<SalesAchievementResult>>(url);
            return resp?.Data;
        }
        catch
        {
            return null;   // no active FY / error — caller reports "no sales"
        }
    }

    private static async Task<ApiResponse<T>> ReadAsync<T>(HttpResponseMessage resp)
    {
        var result = await resp.Content.ReadFromJsonAsync<ApiResponse<T>>();
        if (result == null) return new ApiResponse<T> { Success = false, Message = "No response from server" };
        result.StatusCode = (int)resp.StatusCode;
        return result;
    }
}
