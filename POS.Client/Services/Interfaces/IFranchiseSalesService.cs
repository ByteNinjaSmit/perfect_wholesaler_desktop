using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IFranchiseSalesService
{
    Task<Warehouse?> GetWarehouseAsync();
    Task<ApiResponse<FranchiseSaleCreateResult>> CreateWithPayloadAsync(CreateFranchiseSaleRequest request);
    Task<ApiResponse<FranchiseSaleCreateResult>> UpdateWithPayloadAsync(string id, CreateFranchiseSaleRequest request);
    Task<SaleDetail?> GetDetailAsync(string id);
    Task<ApiResponse<FranchiseSaleCreateResult>> CancelAsync(string id);
    /// <summary>Receive a payment (one or more Cash &amp; Bank legs) against a credit franchise sale.</summary>
    Task<ApiResponse<FranchiseSaleCreateResult>> SettleAsync(string id, SettleSaleRequest request);
    Task<string> GetNextBillNoAsync();
    Task<List<FranchiseSaleListItem>> GetTodayListAsync(string? storeId = null);

    /// <summary>Franchise Sale List report — filtered/paged list scoped to the chosen financial year.</summary>
    Task<PagedResponse<FranchiseSaleListItem>> GetReportAsync(ReportQuery query);

    /// <summary>Header stats for the Franchise Sale List — aggregated over the same filter set.</summary>
    Task<SalesReportSummary> GetSummaryAsync(ReportQuery query);

    /// <summary>Per-branch accounts (sales / received / outstanding + which account received how much), same filters as the list.</summary>
    Task<FranchiseAccountsReport> GetAccountsAsync(ReportQuery query);
}
