using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class SalesService : ISalesService
{
    private readonly HttpClient _http;

    // Drop null optional props so blank fields arrive as `undefined` (Zod rejects null).
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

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
        var resp = await _http.PostAsJsonAsync("sales", request, WriteOpts);
        return await ReadSaleResponseAsync(resp);
    }

    public async Task<ApiResponse<SaleInvoice>> UpdateWithPayloadAsync(string id, CreateSaleRequest request)
    {
        var resp = await _http.PutAsJsonAsync($"sales/{Uri.EscapeDataString(id)}", request, WriteOpts);
        return await ReadSaleResponseAsync(resp);
    }

    // Parses the sale response. On failure, unwraps the server's validation
    // payload ({ message, details: [{ field, message }] }) so the caller can
    // show the exact offending field instead of a bare "Validation failed".
    private static async Task<ApiResponse<SaleInvoice>> ReadSaleResponseAsync(HttpResponseMessage resp)
    {
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = JsonSerializer.Deserialize<ApiErrorBody>(raw);
                if (err != null)
                {
                    if (!string.IsNullOrWhiteSpace(err.Message)) message = err.Message!;
                    if (err.Details is { Count: > 0 })
                    {
                        var fields = string.Join("; ", err.Details.Select(d =>
                            string.IsNullOrWhiteSpace(d.Field)
                                ? d.Message
                                : $"{d.Field}: {d.Message}"));
                        message = $"{message} — {fields}";
                    }
                }
            }
            catch { /* non-JSON body */ }
            return new ApiResponse<SaleInvoice> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }

        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<SaleInvoice>>();
        if (parsed != null) { parsed.Success = true; return parsed; }
        return new ApiResponse<SaleInvoice> { Success = true, StatusCode = (int)resp.StatusCode };
    }

    // Minimal shape of the server's error envelope (errorHandler.middleware).
    private sealed class ApiErrorBody
    {
        [JsonPropertyName("message")] public string? Message { get; set; }
        [JsonPropertyName("details")] public List<FieldError>? Details { get; set; }
    }

    private sealed class FieldError
    {
        [JsonPropertyName("field")]   public string? Field   { get; set; }
        [JsonPropertyName("message")] public string? Message { get; set; }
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

    public async Task<ApiResponse<SaleInvoice>> SettleAsync(string id, SettleSaleRequest request)
    {
        var resp = await _http.PostAsJsonAsync($"sales/{Uri.EscapeDataString(id)}/settle", request, WriteOpts);
        return await ReadSaleResponseAsync(resp);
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

    public async Task<PagedResponse<SaleInvoice>> GetReportAsync(ReportQuery query)
    {
        var url  = "sales".AppendCommonFilters(query, "dateFrom", "dateTo");
        var resp = await _http.GetWithFyAsync<PaginatedApiResponse<SaleInvoice>>(url, query.FinancialYearId);
        return new PagedResponse<SaleInvoice>
        {
            Items      = resp?.Data ?? new List<SaleInvoice>(),
            TotalCount = resp?.Pagination?.Total ?? (resp?.Data?.Count ?? 0),
            Page       = resp?.Pagination?.Page  ?? query.Page,
            PageSize   = resp?.Pagination?.Limit ?? query.PageSize,
        };
    }

    public async Task<SalesReportSummary> GetSummaryAsync(ReportQuery query)
    {
        // Same filter set as the list (via AppendCommonFilters) so header ⇄ rows agree.
        var url  = "sales/summary".AppendCommonFilters(query, "dateFrom", "dateTo");
        var resp = await _http.GetWithFyAsync<ApiResponse<SalesReportSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new SalesReportSummary();
    }

    public async Task<string> GetNextBillNoAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<string>>("sales/next-billno");
        return resp?.Data ?? string.Empty;
    }

    public async Task<SalesmanLookupResult?> LookupSalesmanAsync(string code, string? storeId = null)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var url = $"sales/salesman-lookup?code={Uri.EscapeDataString(code.Trim())}";
        if (!string.IsNullOrWhiteSpace(storeId))
            url += $"&storeId={Uri.EscapeDataString(storeId)}";
        try
        {
            var resp = await _http.GetFromJsonAsync<ApiResponse<SalesmanLookupResult?>>(url);
            return resp?.Data;
        }
        catch
        {
            return null;   // network/parse error — treat as unresolved (field is optional)
        }
    }

    public async Task<SaleCustomerLookup?> LookupCustomerByMobileAsync(string mobile)
    {
        var digits = new string((mobile ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length < 10) return null;
        try
        {
            var resp = await _http.GetFromJsonAsync<ApiResponse<SaleCustomerLookup?>>(
                $"sales/customer-lookup?mobile={Uri.EscapeDataString(digits)}");
            return resp?.Data;
        }
        catch
        {
            return null;   // network/parse error — auto-fill is a convenience, not required
        }
    }

    public async Task<List<SaleInvoice>> GetTodayListAsync(string? storeId = null)
    {
        var today = POS.Client.Helpers.IstDateTime.Today;
        var url   = $"sales?dateFrom={today:yyyy-MM-dd}&dateTo={today:yyyy-MM-dd}&limit=200";
        if (!string.IsNullOrEmpty(storeId))
            url += $"&storeId={Uri.EscapeDataString(storeId)}";
        var resp  = await _http.GetFromJsonAsync<PaginatedApiResponse<SaleInvoice>>(url);
        return resp?.Data ?? [];
    }

    public async Task<SaleForReturn?> GetSaleForReturnAsync(string saleId, string? scopeStoreId = null, string? scopeWarehouseId = null)
    {
        var url = $"returns/sales/from-sale/{Uri.EscapeDataString(saleId)}";
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(scopeStoreId))     qs.Add($"scopeStoreId={Uri.EscapeDataString(scopeStoreId)}");
        if (!string.IsNullOrWhiteSpace(scopeWarehouseId)) qs.Add($"scopeWarehouseId={Uri.EscapeDataString(scopeWarehouseId)}");
        if (qs.Count > 0) url += "?" + string.Join("&", qs);
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleForReturn>>(url);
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

    public async Task<ApiResponse<SaleReturnDetail>> CreateSaleReturnAsync(CreateSaleReturnRequest request)
    {
        var resp = await _http.PostAsJsonAsync("returns/sales", request, WriteOpts);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = JsonSerializer.Deserialize<ApiResponse<object>>(raw);
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            }
            catch { /* non-JSON body */ }
            return new ApiResponse<SaleReturnDetail> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }
        try
        {
            var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<SaleReturnDetail>>();
            if (parsed != null) { parsed.Success = true; return parsed; }
        }
        catch { /* 201 saved — parse best-effort */ }
        return new ApiResponse<SaleReturnDetail> { Success = true, StatusCode = (int)resp.StatusCode };
    }

    public async Task<List<EligibleSale>> GetEligibleSalesListAsync(string? search, string? saleType = null, int limit = 20, string? storeId = null, string? warehouseId = null)
    {
        var url = $"returns/sales/eligible?limit={limit}";
        if (!string.IsNullOrWhiteSpace(search))      url += $"&search={Uri.EscapeDataString(search.Trim())}";
        if (!string.IsNullOrWhiteSpace(saleType))    url += $"&saleType={Uri.EscapeDataString(saleType)}";
        // Store-scoped users are locked to their own store by the server (token) — these
        // filters are honoured for super admins only.
        if (!string.IsNullOrWhiteSpace(storeId))     url += $"&storeId={Uri.EscapeDataString(storeId)}";
        if (!string.IsNullOrWhiteSpace(warehouseId)) url += $"&warehouseId={Uri.EscapeDataString(warehouseId)}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<EligibleSale>>>(url);
        return resp?.Data ?? new List<EligibleSale>();
    }

    public async Task<PagedResponse<SaleReturnListItem>> GetSaleReturnsAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50)
    {
        var url = $"returns/sales?page={page}&limit={pageSize}";
        if (from.HasValue) url += $"&startDate={from.Value:yyyy-MM-dd}T00:00:00.000";
        if (to.HasValue)   url += $"&endDate={to.Value:yyyy-MM-dd}T23:59:59.999";
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<SaleReturnListItem>>(url);
        return new PagedResponse<SaleReturnListItem>
        {
            Items      = resp?.Data ?? new List<SaleReturnListItem>(),
            TotalCount = resp?.Pagination?.Total ?? (resp?.Data?.Count ?? 0),
            Page       = resp?.Pagination?.Page  ?? page,
            PageSize   = resp?.Pagination?.Limit ?? pageSize,
        };
    }

    public async Task<SaleReturnDetail?> GetSaleReturnByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleReturnDetail>>(
            $"returns/sales/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<ApiResponse<object>> CancelSaleReturnAsync(string id)
    {
        var resp = await _http.PostAsync($"returns/sales/{Uri.EscapeDataString(id)}/cancel", null);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = JsonSerializer.Deserialize<ApiResponse<object>>(raw);
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            }
            catch { /* non-JSON body */ }
            return new ApiResponse<object> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<object>>();
        if (parsed != null) { parsed.Success = true; return parsed; }
        return new ApiResponse<object> { Success = true, StatusCode = (int)resp.StatusCode };
    }
}
