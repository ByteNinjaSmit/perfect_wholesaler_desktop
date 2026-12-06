using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Read-only Credit Sales report client (GET /reports/credit-sales). FY travels in the X-Financial-Year-Id header.</summary>
public interface ICreditSaleReportService
{
    /// <param name="status">"due" | "settled" | "all".</param>
    Task<CreditSaleReportResult> GetReportAsync(ReportQuery query, string status);
}
