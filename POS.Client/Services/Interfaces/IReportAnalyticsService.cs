using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// Read-only client for the scope-aware analytics reports (/reports/*). FY travels
/// as the X-Financial-Year-Id header; scope + store scope are enforced server-side.
/// </summary>
public interface IReportAnalyticsService
{
    Task<List<ProductSalesRow>> GetProductSalesAsync(ReportQuery query);
    Task<List<ProductPurchaseRow>> GetProductPurchaseAsync(ReportQuery query);
    Task<List<TransferReportRow>> GetTransfersAsync(ReportQuery query);
    Task<List<FranchiseReportRow>> GetFranchiseAsync(ReportQuery query);
}
