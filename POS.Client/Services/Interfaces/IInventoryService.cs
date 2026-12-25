using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IInventoryService
{
    Task<List<StockItem>> GetStockAsync(string? search = null);
    Task<int> GetStockByProductIdAsync(int productId);

    // Unified, role-aware inventory list (GET /inventory).
    // Backend resolves scope from the JWT + params:
    //   storeId set     -> that store (ignored server-side for store-scoped users)
    //   warehouse=true  -> central warehouse (central admins only)
    //   neither         -> caller's own scope (store user) / warehouse (central admin)
    Task<PagedResponse<InventoryItem>> GetInventoryAsync(
        string? storeId = null,
        bool warehouse = false,
        string? search = null,
        string? stockFilter = null,
        int page = 1,
        int limit = 30,
        CancellationToken ct = default);

    // Valuation totals over the whole stock at the resolved location (all pages),
    // honouring the current search / stock-status filters.
    Task<InventoryValuation> GetInventorySummaryAsync(
        string? storeId = null,
        bool warehouse = false,
        string? search = null,
        string? stockFilter = null);

    // One product's timeline (stock in / out, price changes) at a location, newest first.
    // Same scope rules as GetInventoryAsync.
    Task<PagedResponse<ProductHistoryEntry>> GetProductHistoryAsync(
        string productId, string? storeId, bool warehouse, int page, int limit, CancellationToken ct = default);
}
