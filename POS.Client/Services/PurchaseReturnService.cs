using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class PurchaseReturnService : IPurchaseReturnService
{
    private readonly HttpClient _http;

    // Zod treats null and undefined differently: `z.string().optional()` rejects null.
    // Omit null props entirely so blank optional fields arrive as `undefined`, not `null`.
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public PurchaseReturnService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<PurchaseForReturn>> GetEligiblePurchasesAsync(string? search, int limit = 20)
    {
        var url = $"returns/purchases/eligible?limit={limit}";
        if (!string.IsNullOrWhiteSpace(search))
            url += $"&search={Uri.EscapeDataString(search.Trim())}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<PurchaseForReturn>>>(url);
        return resp?.Data ?? new List<PurchaseForReturn>();
    }

    public async Task<PurchaseForReturn?> GetPurchaseForReturnAsync(string purchaseId)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<PurchaseForReturn>>(
            $"returns/purchases/from-purchase/{Uri.EscapeDataString(purchaseId)}");
        return resp?.Data;
    }

    public async Task<ApiResponse<PurchaseReturnDetail>> CreateAsync(CreatePurchaseReturnRequest request)
    {
        var resp = await _http.PostAsJsonAsync("returns/purchases", request, WriteOpts);

        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            }
            catch { /* non-JSON body */ }
            return new ApiResponse<PurchaseReturnDetail> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }

        // 201 — return IS saved. Body parse best-effort only.
        var body = await resp.Content.ReadAsStringAsync();
        try
        {
            var parsed = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<PurchaseReturnDetail>>(body, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            if (parsed != null) { parsed.Success = true; return parsed; }
        }
        catch { /* the create response is not the full detail shape (e.g. unpopulated supplierId) - read just the number */ }

        // Fallback: keep the saved return number so the printed debit note shows it instead of "Saved".
        var fallback = new ApiResponse<PurchaseReturnDetail> { Success = true, StatusCode = (int)resp.StatusCode };
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("data", out var data) &&
                data.TryGetProperty("referenceNumber", out var refNo) &&
                refNo.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                fallback.Data = new PurchaseReturnDetail { ReferenceNumber = refNo.GetString() ?? string.Empty };
            }
        }
        catch { /* non-JSON body - number stays unknown */ }
        return fallback;
    }

    public async Task<PagedResponse<PurchaseReturnListItem>> GetAllAsync(DateTime? from = null, DateTime? to = null, int page = 1, int pageSize = 50)
    {
        var url = $"returns/purchases?page={page}&limit={pageSize}";
        if (from.HasValue) url += $"&startDate={from.Value:yyyy-MM-dd}T00:00:00.000";
        if (to.HasValue)   url += $"&endDate={to.Value:yyyy-MM-dd}T23:59:59.999";

        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<PurchaseReturnListItem>>(url);
        return new PagedResponse<PurchaseReturnListItem>
        {
            Items      = resp?.Data ?? new List<PurchaseReturnListItem>(),
            TotalCount = resp?.Pagination?.Total ?? (resp?.Data?.Count ?? 0),
            Page       = resp?.Pagination?.Page  ?? page,
            PageSize   = resp?.Pagination?.Limit ?? pageSize,
        };
    }

    public async Task<PurchaseReturnDetail?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<PurchaseReturnDetail>>(
            $"returns/purchases/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<ApiResponse<PurchaseReturnDetail>> UpdateAsync(string id, UpdatePurchaseReturnRequest request)
    {
        var resp = await _http.PutAsJsonAsync($"returns/purchases/{Uri.EscapeDataString(id)}", request, WriteOpts);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            }
            catch { /* non-JSON body */ }
            return new ApiResponse<PurchaseReturnDetail> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<PurchaseReturnDetail>>();
        if (parsed != null) { parsed.Success = true; return parsed; }
        return new ApiResponse<PurchaseReturnDetail> { Success = true, StatusCode = (int)resp.StatusCode };
    }

    public async Task<ApiResponse<object>> CancelAsync(string id)
    {
        var resp = await _http.PostAsync($"returns/purchases/{Uri.EscapeDataString(id)}/cancel", null);
        if (!resp.IsSuccessStatusCode)
        {
            var raw = await resp.Content.ReadAsStringAsync();
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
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
