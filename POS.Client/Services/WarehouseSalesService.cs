using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>
/// Warehouse Selling API client. Every billing call is the shared <see cref="SaleBillingHttpClient"/>
/// bound to <c>warehouse-sales</c>; only the context call and the (absent) salesman lookup differ.
/// </summary>
public class WarehouseSalesService : IWarehouseSalesService
{
    public const string RoutePrefix = "warehouse-sales";

    private readonly HttpClient _http;
    private readonly SaleBillingHttpClient _billing;

    public WarehouseSalesService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
        _billing = new SaleBillingHttpClient(_http, RoutePrefix);
    }

    public Task<ApiResponse<SaleInvoice>> CreateWithPayloadAsync(CreateSaleRequest request) => _billing.CreateAsync(request);

    public Task<ApiResponse<SaleInvoice>> UpdateWithPayloadAsync(string id, CreateSaleRequest request) => _billing.UpdateAsync(id, request);

    public Task<SaleDetail?> GetDetailAsync(string id) => _billing.GetDetailAsync(id);

    public Task<ApiResponse<SaleInvoice>> CancelAsync(string id) => _billing.CancelAsync(id);

    public Task<ApiResponse<SaleInvoice>> SettleAsync(string id, SettleSaleRequest request) => _billing.SettleAsync(id, request);

    public Task<WhatsAppResendResult> ResendWhatsAppReceiptAsync(string id) => _billing.ResendWhatsAppReceiptAsync(id);

    public Task<string> GetNextBillNoAsync() => _billing.GetNextBillNoAsync();

    public Task<SaleCustomerLookup?> LookupCustomerByMobileAsync(string mobile) => _billing.LookupCustomerByMobileAsync(mobile);

    /// <summary>Warehouse bills are not store-scoped, so the location argument is ignored.</summary>
    public Task<List<SaleInvoice>> GetTodayListAsync(string? locationId = null) => _billing.GetTodayListAsync();

    /// <summary>The server has no salesman lookup on the warehouse routes; the salesman box is hidden in this mode.</summary>
    public Task<SalesmanLookupResult?> LookupSalesmanAsync(string code, string? storeId = null)
        => Task.FromResult<SalesmanLookupResult?>(null);

    public Task<PagedResponse<SaleInvoice>> GetReportAsync(ReportQuery query) => _billing.GetReportAsync(query);

    public Task<SalesReportSummary> GetSummaryAsync(ReportQuery query) => _billing.GetSummaryAsync(query);

    public Task<WarehouseAccountsReport> GetAccountsAsync(ReportQuery query) => _billing.GetAccountsAsync<WarehouseAccountsReport>(query);

    public async Task<WarehouseSaleContext?> GetContextAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<WarehouseSaleContext>>($"{RoutePrefix}/context");
        return resp?.Data;
    }
}
