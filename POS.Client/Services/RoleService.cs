using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class RoleService : IRoleService
{
    private readonly HttpClient _http;

    // Optional/nullable props serialize to `undefined` (server zod rejects null).
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public RoleService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<Role>> GetAllAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<Role>>>("roles");
        return resp?.Data ?? new List<Role>();
    }

    public async Task<ApiResponse<Role>> CreateAsync(RoleRequest request)
    {
        var httpResp = await _http.PostAsJsonAsync("roles", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Role>>()
               ?? new ApiResponse<Role> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<Role>> UpdateAsync(string id, RoleRequest request)
    {
        var httpResp = await _http.PatchAsJsonAsync($"roles/{id}", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Role>>()
               ?? new ApiResponse<Role> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<bool>> DeleteAsync(string id)
    {
        var httpResp = await _http.DeleteAsync($"roles/{id}");
        var result = await httpResp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        return new ApiResponse<bool>
        {
            Success = result?.Success ?? false,
            Message = result?.Message ?? "Request failed",
            Data    = result?.Success ?? false,
        };
    }

    public async Task<List<RolePresetInfo>> GetPresetsAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<RolePresetInfo>>>("roles/presets");
        return resp?.Data ?? new List<RolePresetInfo>();
    }

    public async Task<ApiResponse<ApplyRolePresetsResult>> ApplyPresetsAsync(IEnumerable<string> keys)
    {
        var body = new ApplyRolePresetsRequest { Keys = keys.ToList() };
        var httpResp = await _http.PostAsJsonAsync("roles/presets/apply", body, WriteOpts);
        var result = await httpResp.Content.ReadFromJsonAsync<ApiResponse<ApplyRolePresetsResult>>()
                     ?? new ApiResponse<ApplyRolePresetsResult> { Success = false, Message = "No response from server" };
        result.StatusCode = (int)httpResp.StatusCode;
        return result;
    }
}
