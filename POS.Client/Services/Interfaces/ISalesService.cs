using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface ISalesService : ISaleBillingApi
{
    Task<ApiResponse<SaleInvoice>> CreateAsync(SaleInvoice invoice);
    Task<SaleInvoice?> GetByIdAsync(int id);

    /// <summary>Receive a payment against an outstanding credit sale (money-in only).</summary>
    Task<ApiResponse<SaleInvoice>> SettleAsync(string id, SettleSaleRequest request);
    Task<SaleInvoice?> GetByBillNoAsync(string billNo);
    Task<PagedResponse<SaleInvoice>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50);

    /// <summary>Sales List report — filtered/paged list scoped to the chosen financial year.</summary>
    Task<PagedResponse<SaleInvoice>> GetReportAsync(ReportQuery query);

    /// <summary>Aggregate stats (bills / revenue / paid / pending / tender split) for the same filters as the list.</summary>
    Task<SalesReportSummary> GetSummaryAsync(ReportQuery query);
    Task<ApiResponse<SaleInvoice>> UpdateAsync(SaleInvoice invoice);

    Task<SaleForReturn?> GetSaleForReturnAsync(string saleId, string? scopeStoreId = null, string? scopeWarehouseId = null);
    Task<List<SaleForReturn>> GetEligibleSalesAsync(string search, int limit = 15);
    Task<ApiResponse<SaleReturnDetail>> CreateSaleReturnAsync(CreateSaleReturnRequest request);

    // ── Sale Return module (list / detail / cancel / eligible-list) ──
    Task<List<EligibleSale>> GetEligibleSalesListAsync(string? search, string? saleType = null, int limit = 20, string? storeId = null, string? warehouseId = null);
    Task<PagedResponse<SaleReturnListItem>> GetSaleReturnsAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50);
    Task<SaleReturnDetail?> GetSaleReturnByIdAsync(string id);
    Task<ApiResponse<object>> CancelSaleReturnAsync(string id);
}
