using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only salesperson-wise sales report client. The chosen financial year travels as the
/// X-Financial-Year-Id header; store scope is also enforced server-side from the token.
/// </summary>
public interface ISalespersonReportService
{
    /// <summary>Per-salesperson sales figures + grand totals for the date range / store.</summary>
    Task<SalespersonSummary> GetSummaryAsync(ReportQuery query);
}
