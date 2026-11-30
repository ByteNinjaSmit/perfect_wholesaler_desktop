using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IDashboardKpiService
{
    /// <summary>
    /// GET /dashboard/kpis. <paramref name="storeId"/> is sent only when a store is
    /// selected (a store-scoped token is pinned server-side). Returns null when the
    /// endpoint is unavailable so the dashboard can degrade without an error banner.
    /// </summary>
    Task<DashboardKpis?> GetKpisAsync(string? storeId, CancellationToken ct = default);
}
