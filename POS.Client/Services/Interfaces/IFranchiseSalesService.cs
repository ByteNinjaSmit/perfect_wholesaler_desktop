using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IFranchiseSalesService
{
    Task<Warehouse?> GetWarehouseAsync();
    Task<ApiResponse<FranchiseSaleCreateResult>> CreateWithPayloadAsync(CreateFranchiseSaleRequest request);
    Task<SaleDetail?> GetDetailAsync(string id);
    Task<ApiResponse<FranchiseSaleCreateResult>> CancelAsync(string id);
    Task<string> GetNextBillNoAsync();
    Task<List<FranchiseSaleListItem>> GetTodayListAsync(string? storeId = null);

    /// <summary>Franchise Sale List report — filtered/paged list scoped to the chosen financial year.</summary>
    Task<PagedResponse<FranchiseSaleListItem>> GetReportAsync(ReportQuery query);
}
