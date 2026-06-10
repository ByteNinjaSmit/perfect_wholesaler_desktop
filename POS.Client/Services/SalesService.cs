using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class SalesService : ISalesService
{
    private readonly HttpClient _http;

    public SalesService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    // Legacy — sends SaleInvoice (UI model) as-is. Kept for compatibility.
    public async Task<ApiResponse<SaleInvoice>> CreateAsync(SaleInvoice invoice)
    {
        var resp = await _http.PostAsJsonAsync("sales", invoice);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<SaleInvoice>>()
               ?? new ApiResponse<SaleInvoice> { Success = false };
    }

    // Preferred — sends CreateSaleRequest (backend-shaped payload).
    public async Task<ApiResponse<SaleInvoice>> CreateWithPayloadAsync(CreateSaleRequest request)
    {
        var resp = await _http.PostAsJsonAsync("sales", request);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<SaleInvoice>>()
               ?? new ApiResponse<SaleInvoice> { Success = false };
    }

    public async Task<ApiResponse<SaleInvoice>> UpdateWithPayloadAsync(string id, CreateSaleRequest request)
    {
        var resp = await _http.PutAsJsonAsync($"sales/{Uri.EscapeDataString(id)}", request);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<SaleInvoice>>()
               ?? new ApiResponse<SaleInvoice> { Success = false };
    }

    public async Task<SaleInvoice?> GetByIdAsync(int id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleInvoice>>($"sales/{id}");
        return resp?.Data;
    }

    public async Task<SaleDetail?> GetDetailAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleDetail>>($"sales/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<ApiResponse<SaleInvoice>> CancelAsync(string id)
    {
        var resp = await _http.PostAsync($"sales/{Uri.EscapeDataString(id)}/cancel", null);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<SaleInvoice>>()
               ?? new ApiResponse<SaleInvoice> { Success = false };
    }

    public async Task<SaleInvoice?> GetByBillNoAsync(string billNo)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleInvoice>>($"sales/billno/{Uri.EscapeDataString(billNo)}");
        return resp?.Data;
    }

    public async Task<PagedResponse<SaleInvoice>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50)
    {
        var url = $"sales?page={page}&pageSize={pageSize}";
        if (from.HasValue) url += $"&from={from.Value:yyyy-MM-dd}";
        if (to.HasValue)   url += $"&to={to.Value:yyyy-MM-dd}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<PagedResponse<SaleInvoice>>>(url);
        return resp?.Data ?? new PagedResponse<SaleInvoice>();
    }

    public async Task<ApiResponse<SaleInvoice>> UpdateAsync(SaleInvoice invoice)
    {
        var resp = await _http.PutAsJsonAsync($"sales/{invoice.Id}", invoice);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<SaleInvoice>>()
               ?? new ApiResponse<SaleInvoice> { Success = false };
    }

    public async Task<string> GetNextBillNoAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<string>>("sales/next-billno");
        return resp?.Data ?? string.Empty;
    }

    public async Task<List<SaleInvoice>> GetTodayListAsync(string? storeId = null)
    {
        var today = DateTime.Today;
        var url   = $"sales?dateFrom={today:yyyy-MM-dd}&dateTo={today:yyyy-MM-dd}&limit=200";
        if (!string.IsNullOrEmpty(storeId))
            url += $"&storeId={Uri.EscapeDataString(storeId)}";
        var resp  = await _http.GetFromJsonAsync<PaginatedApiResponse<SaleInvoice>>(url);
        return resp?.Data ?? [];
    }

    public async Task<SaleForReturn?> GetSaleForReturnAsync(string saleId)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleForReturn>>(
            $"returns/sales/from-sale/{Uri.EscapeDataString(saleId)}");
        return resp?.Data;
    }

    public async Task<List<SaleForReturn>> GetEligibleSalesAsync(string search, int limit = 15)
    {
        var url  = $"returns/sales/eligible?limit={limit}";
        if (!string.IsNullOrWhiteSpace(search))
            url += $"&search={Uri.EscapeDataString(search)}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<SaleForReturn>>>(url);
        return resp?.Data ?? new List<SaleForReturn>();
    }

    public async Task<ApiResponse<object>> CreateSaleReturnAsync(CreateSaleReturnRequest request)
    {
        var resp = await _http.PostAsJsonAsync("returns/sales", request);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<object>>()
               ?? new ApiResponse<object> { Success = false };
    }
}
