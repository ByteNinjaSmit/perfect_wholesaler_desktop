using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only profit reporting client. The chosen financial year travels as the
/// X-Financial-Year-Id header; store scope is enforced server-side from the token,
/// so a store-scoped user always gets only their own store's figures.
/// </summary>
public interface IProfitReportService
{
    /// <summary>Per-entity profit (company / warehouse / each store) for the date range.</summary>
    Task<ProfitSummary> GetSummaryAsync(ReportQuery query);

    /// <summary>Per-product profit drilldown for the selected scope.</summary>
    Task<List<ProfitProductRow>> GetByProductAsync(ReportQuery query);
}
