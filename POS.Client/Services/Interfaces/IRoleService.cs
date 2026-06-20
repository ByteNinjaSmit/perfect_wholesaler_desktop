using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IRoleService
{
    Task<List<Role>> GetAllAsync();
    Task<ApiResponse<Role>> CreateAsync(RoleRequest request);
    Task<ApiResponse<Role>> UpdateAsync(string id, RoleRequest request);
    Task<ApiResponse<bool>> DeleteAsync(string id);
}
