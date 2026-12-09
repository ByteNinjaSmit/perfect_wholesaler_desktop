using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>
/// The narrow slice of the sales API the billing screen (SalesViewModel) needs. Retail billing
/// binds it to <c>sales/…</c> (<see cref="ISalesService"/>), Warehouse Selling to
/// <c>warehouse-sales/…</c> (<see cref="IWarehouseSalesService"/>) — one screen, two back ends.
/// </summary>
public interface ISaleBillingApi
{
    Task<ApiResponse<SaleInvoice>> CreateWithPayloadAsync(CreateSaleRequest request);
    Task<ApiResponse<SaleInvoice>> UpdateWithPayloadAsync(string id, CreateSaleRequest request);
    Task<SaleDetail?> GetDetailAsync(string id);
    Task<ApiResponse<SaleInvoice>> CancelAsync(string id);
    Task<string> GetNextBillNoAsync();

    /// <summary>Most recent real customer on file for a mobile number (null when none / walk-in only).</summary>
    Task<SaleCustomerLookup?> LookupCustomerByMobileAsync(string mobile);

    /// <summary>Resolve a salesman code/id within the store scope (null when not found).</summary>
    Task<SalesmanLookupResult?> LookupSalesmanAsync(string code, string? storeId = null);

    /// <summary>Today's bills (IST) for the Today panel; <paramref name="locationId"/> is the selected store (null for the warehouse).</summary>
    Task<List<SaleInvoice>> GetTodayListAsync(string? locationId = null);
}
