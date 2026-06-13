using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IPurchaseService
{
    Task<ApiResponse<PurchaseInvoice>> CreateAsync(CreatePurchaseRequest request);
    Task<PurchaseInvoice?> GetByIdAsync(string id);
    Task<PagedResponse<PurchaseInvoice>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50);
    Task<ApiResponse<PurchaseInvoice>> UpdateAsync(PurchaseInvoice invoice);
    Task<List<Supplier>> SearchSuppliersAsync(string query);
    Task<string> GetNextBillNoAsync();
}
