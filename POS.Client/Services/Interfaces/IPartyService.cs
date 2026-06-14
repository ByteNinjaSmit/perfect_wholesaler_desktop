using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IPartyService
{
    Task<PagedResponse<Party>> GetAllAsync(int page = 1, int pageSize = 50, string? search = null, string? type = null);
    Task<Party?> GetByIdAsync(string id);
    Task<ApiResponse<Party>> CreateAsync(Party party);
    Task<ApiResponse<Party>> UpdateAsync(Party party);
    Task<ApiResponse<bool>> DeleteAsync(string id);
}
