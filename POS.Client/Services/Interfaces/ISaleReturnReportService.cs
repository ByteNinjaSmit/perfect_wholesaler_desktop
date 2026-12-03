using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only Sale Return Report client (GET /reports/sale-returns). The chosen financial
/// year travels as the X-Financial-Year-Id header; store scope is enforced server-side.
/// </summary>
public interface ISaleReturnReportService
{
    /// <summary>One page of the given tab plus the whole-filter summary.</summary>
    Task<SaleReturnReportResult> GetReportAsync(ReportQuery query, string view, string? mode, string? settlementType);
}
