using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IUserService
{
    Task<PagedResponse<AppUser>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null);
    Task<ApiResponse<AppUser>> CreateAsync(UserCreateRequest request);
    Task<ApiResponse<AppUser>> UpdateAsync(string id, UserUpdateRequest request);
    Task<ApiResponse<bool>> DeactivateAsync(string id);

    /// <summary>
    /// Super-admin password reset for another user. The server revokes every
    /// session of the target user, so they are signed out of all devices.
    /// </summary>
    Task<ApiResponse<bool>> ResetPasswordAsync(string id, string newPassword);
}
