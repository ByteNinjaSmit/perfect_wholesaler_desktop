using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Services;

/// <summary>
/// The HTTP bodies of the shared billing calls, parameterised by route prefix. Both
/// <see cref="SalesService"/> (<c>sales</c>) and <see cref="WarehouseSalesService"/>
/// (<c>warehouse-sales</c>) delegate here, so create / update / detail / cancel / settle /
/// next-bill-no / customer-lookup / today-list exist once. Never exposes a null JSON value
/// (the server's Zod schemas reject <c>null</c> for optional fields).
/// </summary>
internal sealed class SaleBillingHttpClient
{
    private readonly HttpClient _http;
    private readonly string _basePath;

    /// <summary>Drop null optional props so blank fields arrive as <c>undefined</c>.</summary>
    internal static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public SaleBillingHttpClient(HttpClient http, string basePath)
    {
        _http = http;
        _basePath = basePath.Trim('/');
    }

    /// <summary>The route prefix this client talks to (<c>sales</c> / <c>warehouse-sales</c>).</summary>
    public string BasePath => _basePath;

    private string Route(string suffix = "") => string.IsNullOrEmpty(suffix) ? _basePath : $"{_basePath}/{suffix}";
    private string IdRoute(string id, string suffix = "")
        => Route(string.IsNullOrEmpty(suffix) ? Uri.EscapeDataString(id) : $"{Uri.EscapeDataString(id)}/{suffix}");

    public async Task<ApiResponse<SaleInvoice>> CreateAsync(CreateSaleRequest request)
    {
        var resp = await _http.PostAsJsonAsync(Route(), request, WriteOpts);
        return await ReadSaleResponseAsync(resp);
    }

    public async Task<ApiResponse<SaleInvoice>> UpdateAsync(string id, CreateSaleRequest request)
    {
        var resp = await _http.PutAsJsonAsync(IdRoute(id), request, WriteOpts);
        return await ReadSaleResponseAsync(resp);
    }

    public async Task<SaleDetail?> GetDetailAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleDetail>>(IdRoute(id));
        return resp?.Data;
    }

    public async Task<ApiResponse<SaleInvoice>> CancelAsync(string id)
    {
        var resp = await _http.PostAsync(IdRoute(id, "cancel"), null);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<SaleInvoice>>()
               ?? new ApiResponse<SaleInvoice> { Success = false };
    }

    public async Task<ApiResponse<SaleInvoice>> SettleAsync(string id, SettleSaleRequest request)
    {
        var resp = await _http.PostAsJsonAsync(IdRoute(id, "settle"), request, WriteOpts);
        return await ReadSaleResponseAsync(resp);
    }

    /// <summary>POST {base}/{id}/whatsapp-receipt. A rejected call (cooldown, no mobile…) comes back as Sent=false with the server's message.</summary>
    public async Task<WhatsAppResendResult> ResendWhatsAppReceiptAsync(string id)
    {
        var resp = await _http.PostAsync(IdRoute(id, "whatsapp-receipt"), null);
        if (!resp.IsSuccessStatusCode)
        {
            string message = $"Server returned {(int)resp.StatusCode}.";
            try
            {
                var err = JsonSerializer.Deserialize<ApiErrorBody>(await resp.Content.ReadAsStringAsync());
                if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message!;
            }
            catch { /* non-JSON body */ }
            return new WhatsAppResendResult(false, message);
        }
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<WhatsAppResendResult>>();
        return parsed?.Data ?? new WhatsAppResendResult(false, parsed?.Message ?? string.Empty);
    }

    public async Task<string> GetNextBillNoAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<string>>(Route("next-billno"));
        return resp?.Data ?? string.Empty;
    }

    public async Task<SaleCustomerLookup?> LookupCustomerByMobileAsync(string mobile)
    {
        var digits = new string((mobile ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length < IndianFormats.MobileLength) return null;
        try
        {
            var resp = await _http.GetFromJsonAsync<ApiResponse<SaleCustomerLookup?>>(
                Route($"customer-lookup?mobile={Uri.EscapeDataString(digits)}"));
            return resp?.Data;
        }
        catch
        {
            return null;   // network/parse error — auto-fill is a convenience, not required
        }
    }

    public async Task<List<SaleInvoice>> GetTodayListAsync(string? storeId = null)
    {
        var today = IstDateTime.Today;
        var url = $"{_basePath}?dateFrom={today:yyyy-MM-dd}&dateTo={today:yyyy-MM-dd}&limit={SaleBillingModes.TodayListLimit}";
        if (!string.IsNullOrEmpty(storeId))
            url += $"&storeId={Uri.EscapeDataString(storeId)}";
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<SaleInvoice>>(url);
        return resp?.Data ?? [];
    }

    /// <summary>
    /// Report list (<c>GET {base}?page&amp;limit&amp;dateFrom&amp;dateTo&amp;search&amp;status&amp;billType&amp;paymentStatus…</c>),
    /// paged, scoped to the query's financial year (<c>X-Financial-Year-Id</c>).
    /// </summary>
    public async Task<PagedResponse<SaleInvoice>> GetReportAsync(ReportQuery query)
    {
        var url  = _basePath.AppendCommonFilters(query, ReportDateFromParam, ReportDateToParam);
        var resp = await _http.GetWithFyAsync<PaginatedApiResponse<SaleInvoice>>(url, query.FinancialYearId);
        return new PagedResponse<SaleInvoice>
        {
            Items      = resp?.Data ?? new List<SaleInvoice>(),
            TotalCount = resp?.Pagination?.Total ?? (resp?.Data?.Count ?? 0),
            Page       = resp?.Pagination?.Page  ?? query.Page,
            PageSize   = resp?.Pagination?.Limit ?? query.PageSize,
        };
    }

    /// <summary>Header stats over the same filter set as <see cref="GetReportAsync"/>, so header and rows agree.</summary>
    public async Task<SalesReportSummary> GetSummaryAsync(ReportQuery query)
    {
        var url  = Route("summary").AppendCommonFilters(query, ReportDateFromParam, ReportDateToParam);
        var resp = await _http.GetWithFyAsync<ApiResponse<SalesReportSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new SalesReportSummary();
    }

    /// <summary>The accounts report (<c>{base}/accounts</c>): grouped bills with the Cash / Bank / UPI split, same filters as the list.</summary>
    public async Task<TReport> GetAccountsAsync<TReport>(ReportQuery query) where TReport : new()
    {
        var url  = Route("accounts").AppendCommonFilters(query, ReportDateFromParam, ReportDateToParam);
        var resp = await _http.GetWithFyAsync<ApiResponse<TReport>>(url, query.FinancialYearId);
        return resp is { Data: not null } ? resp.Data : new TReport();
    }

    private const string ReportDateFromParam = "dateFrom";
    private const string ReportDateToParam   = "dateTo";

    // Parses the sale response. On failure, unwraps the server's validation
    // payload ({ message, details: [{ field, message }] }) so the caller can
    // show the exact offending field instead of a bare "Validation failed".
    internal static async Task<ApiResponse<SaleInvoice>> ReadSaleResponseAsync(HttpResponseMessage resp)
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
}
