using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface ISalesService
{
    Task<ApiResponse<SaleInvoice>> CreateAsync(SaleInvoice invoice);
    Task<ApiResponse<SaleInvoice>> CreateWithPayloadAsync(CreateSaleRequest request);
    Task<SaleInvoice?> GetByIdAsync(int id);
    Task<SaleInvoice?> GetByBillNoAsync(string billNo);
    Task<PagedResponse<SaleInvoice>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50);
    Task<ApiResponse<SaleInvoice>> UpdateAsync(SaleInvoice invoice);
    Task<string> GetNextBillNoAsync();
    Task<List<SaleInvoice>> GetTodayListAsync();
}
