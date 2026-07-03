using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Monthly staff incentive operations (modules/staff-incentive).</summary>
public interface IStaffIncentiveService
{
    Task<PagedResponse<StaffIncentive>> GetPagedAsync(int page = 1, int pageSize = 30,
        string? staffId = null, string? month = null, bool? settled = null, string? storeId = null);
    Task<ApiResponse<StaffIncentive>> UpsertAsync(UpsertIncentiveRequest request);
    Task<ApiResponse<StaffIncentive>> SettleAsync(string id);

    /// <summary>Sales achievement for a salesman in a month (YYYY-MM), from recorded sales.</summary>
    Task<SalesAchievementResult?> GetAchievementAsync(string staffId, string month);
}
