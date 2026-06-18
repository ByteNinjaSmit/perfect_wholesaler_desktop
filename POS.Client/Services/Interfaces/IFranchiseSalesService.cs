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
}
