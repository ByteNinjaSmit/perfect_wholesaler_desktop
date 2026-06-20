using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Cash advance operations (modules/cash-advances).</summary>
public interface ICashAdvanceService
{
    Task<PagedResponse<CashAdvance>> GetPagedAsync(int page = 1, int pageSize = 30,
        string? status = null, string? counterpartyType = null, string? counterpartyId = null,
        string? startDate = null, string? endDate = null, string? storeId = null);
    Task<AdvanceStats?> GetStatsAsync(string? storeId = null);
    Task<ApiResponse<CashAdvance>> CreateAsync(CreateAdvanceRequest request);
    Task<ApiResponse<CashAdvance>> RepayAsync(string id, RepayAdvanceRequest request);
    Task<ApiResponse<CashAdvance>> CancelAsync(string id);
}
