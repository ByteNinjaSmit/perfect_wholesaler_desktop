using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Client for the separate Dead Stock Inventory API (/dead-stock-inventory).
/// Scope (store vs warehouse vs all) is enforced server-side from the JWT;
/// store-scoped users are pinned to their own store regardless of params.
/// </summary>
public interface IDeadStockService
{
    Task<DeadStockOverview> GetOverviewAsync(string? storeId = null);

    Task<PagedResponse<DeadStockEntry>> GetEntriesAsync(
        string? locationType = null,
        string? storeId = null,
        bool warehouse = false,
        string? status = null,
        string? reason = null,
        string? search = null,
        int page = 1,
        int limit = 30);

    Task<DeadStockDetail?> GetByIdAsync(string id);

    Task<DeadStockEntry?> CreateAsync(CreateDeadStockRequest request);
    Task UpdateStatusAsync(string id, UpdateDeadStockStatusRequest request);
    Task AdjustQuantityAsync(string id, AdjustDeadStockQtyRequest request);
    Task MoveAsync(string id, MoveDeadStockRequest request);
    Task DeleteAsync(string id);
}
