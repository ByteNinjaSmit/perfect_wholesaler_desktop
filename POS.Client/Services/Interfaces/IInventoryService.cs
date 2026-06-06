using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IInventoryService
{
    Task<List<StockItem>> GetStockAsync(string? search = null);
    Task<DashboardStats> GetDashboardStatsAsync();
    Task<int> GetStockByProductIdAsync(int productId);
}
