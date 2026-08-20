using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class UserService : IUserService
{
    private readonly HttpClient _http;

    public UserService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<PagedResponse<AppUser>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null)
    {
        var url = $"users?page={page}&limit={pageSize}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search)}";
        if (isActive.HasValue) url += $"&isActive={(isActive.Value ? "true" : "false")}";

        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<AppUser>>(url);
        if (resp == null) return new PagedResponse<AppUser>();

        return new PagedResponse<AppUser>
        {
            Items      = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page       = resp.Pagination.Page,
            PageSize   = resp.Pagination.Limit,
        };
    }

    public async Task<ApiResponse<AppUser>> CreateAsync(UserCreateRequest request)
    {
        var httpResp = await _http.PostAsJsonAsync("users", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<AppUser>>()
               ?? new ApiResponse<AppUser> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<AppUser>> UpdateAsync(string id, UserUpdateRequest request)
    {
        var httpResp = await _http.PatchAsJsonAsync($"users/{id}", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<AppUser>>()
               ?? new ApiResponse<AppUser> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<bool>> DeactivateAsync(string id)
    {
        var httpResp = await _http.DeleteAsync($"users/{id}");
        var result = await httpResp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        return ToBoolResponse(result);
    }

    public async Task<ApiResponse<bool>> ResetPasswordAsync(string id, string newPassword)
    {
        var httpResp = await _http.PostAsJsonAsync($"users/{id}/reset-password",
            new UserPasswordResetRequest { NewPassword = newPassword });
        var result = await httpResp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        return ToBoolResponse(result);
    }

    /// <summary>Collapse a data-less API envelope into a boolean result.</summary>
    private static ApiResponse<bool> ToBoolResponse(ApiResponse<object>? result) => new()
    {
        Success = result?.Success ?? false,
        Message = result?.Message ?? "Request failed",
        Data    = result?.Success ?? false,
    };
}
