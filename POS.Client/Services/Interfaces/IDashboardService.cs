using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IDashboardService
{
    // Aggregates the dashboard KPIs from the live module endpoints. The backend
    // has no single /dashboard route, so this composes sales, purchases,
    // inventory, products and ledger. Each section degrades independently — a
    // failure in one endpoint leaves the rest of the stats intact.
    Task<DashboardStats> GetStatsAsync();
}
