using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only Day Book client. The chosen financial year travels as the
/// X-Financial-Year-Id header; store scope is enforced server-side from the token,
/// so a store-scoped user always gets only their own store's figures.
/// </summary>
public interface IDayBookReportService
{
    /// <summary>Owner-facing daily snapshot (sales / profit / cash / collections / stats).</summary>
    Task<DayBookSummary> GetSummaryAsync(ReportQuery query);
}
