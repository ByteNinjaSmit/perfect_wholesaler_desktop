using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class PurchaseService : IPurchaseService
{
    private readonly HttpClient _http;

    public PurchaseService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<ApiResponse<PurchaseInvoice>> CreateAsync(CreatePurchaseRequest request)
    {
        var resp = await _http.PostAsJsonAsync("purchase", request);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<PurchaseInvoice>>() ?? new ApiResponse<PurchaseInvoice> { Success = false };
    }

    public async Task<PurchaseInvoice?> GetByIdAsync(int id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<PurchaseInvoice>>($"purchase/{id}");
        return resp?.Data;
    }

    public async Task<PagedResponse<PurchaseInvoice>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50)
    {
        var url = $"purchase?page={page}&pageSize={pageSize}";
        if (from.HasValue) url += $"&from={from.Value:yyyy-MM-dd}";
        if (to.HasValue) url += $"&to={to.Value:yyyy-MM-dd}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<PagedResponse<PurchaseInvoice>>>(url);
        return resp?.Data ?? new PagedResponse<PurchaseInvoice>();
    }

    public async Task<ApiResponse<PurchaseInvoice>> UpdateAsync(PurchaseInvoice invoice)
    {
        var resp = await _http.PutAsJsonAsync($"purchase/{invoice.Id}", invoice);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<PurchaseInvoice>>() ?? new ApiResponse<PurchaseInvoice> { Success = false };
    }

    public async Task<List<Supplier>> SearchSuppliersAsync(string query)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<Supplier>>>($"suppliers/search?q={Uri.EscapeDataString(query)}");
        return resp?.Data ?? new List<Supplier>();
    }

    public async Task<string> GetNextBillNoAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<string>>("purchase/next-billno");
        return resp?.Data ?? string.Empty;
    }
}
