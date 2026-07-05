using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IPurchaseService
{
    Task<ApiResponse<PurchaseInvoice>> CreateAsync(CreatePurchaseRequest request);
    Task<PurchaseInvoice?> GetByIdAsync(string id);
    Task<PagedResponse<PurchaseInvoice>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50);

    /// <summary>Purchase List report — filtered/paged list scoped to the chosen financial year.</summary>
    Task<PagedResponse<PurchaseInvoice>> GetReportAsync(ReportQuery query);

    /// <summary>Header stats for the Purchase List — aggregated over the same filter set.</summary>
    Task<PurchaseReportSummary> GetSummaryAsync(ReportQuery query);

    /// <summary>Cancel a purchase (reverses warehouse stock atomically).</summary>
    Task<ApiResponse<object>> CancelAsync(string id);

    Task<ApiResponse<PurchaseInvoice>> UpdateAsync(PurchaseInvoice invoice);
    Task<List<Supplier>> SearchSuppliersAsync(string query);
    Task<string> GetNextBillNoAsync();
}
