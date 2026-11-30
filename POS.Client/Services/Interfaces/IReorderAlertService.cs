using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only reorder-alert report client (products at or below their reorder level).
/// Store scope is also enforced server-side from the token.
/// </summary>
public interface IReorderAlertService
{
    /// <summary>Products to reorder + totals for the store scope in <paramref name="query"/>.</summary>
    Task<ReorderAlertSummary> GetAlertsAsync(ReportQuery query);
}
