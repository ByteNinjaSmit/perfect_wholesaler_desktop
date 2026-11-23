using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IRoleService
{
    Task<List<Role>> GetAllAsync();
    Task<ApiResponse<Role>> CreateAsync(RoleRequest request);
    Task<ApiResponse<Role>> UpdateAsync(string id, RoleRequest request);
    Task<ApiResponse<bool>> DeleteAsync(string id);

    /// <summary>GET /roles/presets — the server-owned preset catalogue with per-business created state.</summary>
    Task<List<RolePresetInfo>> GetPresetsAsync();

    /// <summary>POST /roles/presets/apply — idempotent; creates missing preset roles, reports skipped ones.</summary>
    Task<ApiResponse<ApplyRolePresetsResult>> ApplyPresetsAsync(IEnumerable<string> keys);
}
