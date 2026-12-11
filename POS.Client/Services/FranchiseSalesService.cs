using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class FranchiseSalesService : IFranchiseSalesService
{
    private readonly HttpClient _http;

    // Drop null optional props so blank fields arrive as `undefined` (Zod rejects null).
    private static readonly JsonSerializerOptions WriteOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public FranchiseSalesService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    // Source warehouse (central) — same endpoint the Transfer screen uses.
    public async Task<Warehouse?> GetWarehouseAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Warehouse>>("warehouse");
        return resp?.Data;
    }

    public async Task<ApiResponse<FranchiseSaleCreateResult>> CreateWithPayloadAsync(CreateFranchiseSaleRequest request)
    {
        var resp = await _http.PostAsJsonAsync("franchise-sales", request, WriteOpts);
        return await ReadResponseAsync(resp);
    }

    public async Task<ApiResponse<FranchiseSaleCreateResult>> UpdateWithPayloadAsync(string id, CreateFranchiseSaleRequest request)
    {
        var resp = await _http.PutAsJsonAsync($"franchise-sales/{Uri.EscapeDataString(id)}", request, WriteOpts);
        return await ReadResponseAsync(resp);
    }

    public async Task<SaleDetail?> GetDetailAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<SaleDetail>>($"franchise-sales/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<ApiResponse<FranchiseSaleCreateResult>> CancelAsync(string id)
    {
        var resp = await _http.PostAsync($"franchise-sales/{Uri.EscapeDataString(id)}/cancel", null);
        return await ReadResponseAsync(resp);
    }

    public async Task<ApiResponse<FranchiseSaleCreateResult>> SettleAsync(string id, SettleSaleRequest request)
    {
        var resp = await _http.PostAsJsonAsync($"franchise-sales/{Uri.EscapeDataString(id)}/settle", request, WriteOpts);
        return await ReadResponseAsync(resp);
    }

    public async Task<string> GetNextBillNoAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<string>>("franchise-sales/next-billno");
        return resp?.Data ?? string.Empty;
    }

    public async Task<List<FranchiseSaleListItem>> GetTodayListAsync(string? storeId = null)
    {
        var today = POS.Client.Helpers.IstDateTime.Today;
        var url = $"franchise-sales?dateFrom={today:yyyy-MM-dd}&dateTo={today:yyyy-MM-dd}&limit=200";
        if (!string.IsNullOrEmpty(storeId))
            url += $"&storeId={Uri.EscapeDataString(storeId)}";
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<FranchiseSaleListItem>>(url);
        return resp?.Data ?? [];
    }

    public async Task<PagedResponse<FranchiseSaleListItem>> GetReportAsync(ReportQuery query)
    {
        var url  = "franchise-sales".AppendCommonFilters(query, "dateFrom", "dateTo");
        var resp = await _http.GetWithFyAsync<PaginatedApiResponse<FranchiseSaleListItem>>(url, query.FinancialYearId);
        return new PagedResponse<FranchiseSaleListItem>
        {
            Items      = resp?.Data ?? new List<FranchiseSaleListItem>(),
            TotalCount = resp?.Pagination?.Total ?? (resp?.Data?.Count ?? 0),
            Page       = resp?.Pagination?.Page  ?? query.Page,
            PageSize   = resp?.Pagination?.Limit ?? query.PageSize,
        };
    }

    public async Task<SalesReportSummary> GetSummaryAsync(ReportQuery query)
    {
        // Same filter set as the list (AppendCommonFilters) so header ⇄ rows agree.
        var url  = "franchise-sales/summary".AppendCommonFilters(query, "dateFrom", "dateTo");
        var resp = await _http.GetWithFyAsync<ApiResponse<SalesReportSummary>>(url, query.FinancialYearId);
        return resp?.Data ?? new SalesReportSummary();
    }

    public async Task<FranchiseAccountsReport> GetAccountsAsync(ReportQuery query)
    {
        var url  = "franchise-sales/accounts".AppendCommonFilters(query, "dateFrom", "dateTo");
        var resp = await _http.GetWithFyAsync<ApiResponse<FranchiseAccountsReport>>(url, query.FinancialYearId);
        return resp?.Data ?? new FranchiseAccountsReport();
    }

    public async Task<FranchiseBranchAccountDetail> GetBranchAccountAsync(string storeId, string? financialYearId)
    {
        var url  = $"franchise-sales/branches/{Uri.EscapeDataString(storeId)}/account";
        var resp = await _http.GetWithFyAsync<ApiResponse<FranchiseBranchAccountDetail>>(url, financialYearId);
        return resp?.Data ?? throw new InvalidOperationException("The branch account could not be loaded.");
    }

    public async Task<FranchiseBranchStatement> GetBranchStatementAsync(string storeId, DateTime? from, DateTime? to, string? financialYearId)
    {
        var query = new List<string>();
        if (from.HasValue) query.Add($"from={from.Value:yyyy-MM-dd}");
        if (to.HasValue) query.Add($"to={to.Value:yyyy-MM-dd}");
        var url = $"franchise-sales/branches/{Uri.EscapeDataString(storeId)}/statement" + (query.Count > 0 ? "?" + string.Join("&", query) : string.Empty);
        var resp = await _http.GetWithFyAsync<ApiResponse<FranchiseBranchStatement>>(url, financialYearId);
        return resp?.Data ?? throw new InvalidOperationException("The branch statement could not be loaded.");
    }

    private static string BranchPath(string storeId) => $"franchise-sales/branches/{Uri.EscapeDataString(storeId)}";

    private static string LedgerRange(string path, DateTime from, DateTime to) =>
        $"{path}?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    public async Task<FranchiseLedger> GetLedgerAsync(string storeId, DateTime from, DateTime to)
    {
        var resp = await _http.GetAsync(LedgerRange($"{BranchPath(storeId)}/ledger", from, to));
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<FranchiseLedger>>();
        return parsed?.Data ?? throw new InvalidOperationException("The ledger could not be loaded.");
    }

    public async Task<byte[]> DownloadLedgerPdfAsync(string storeId, DateTime from, DateTime to)
    {
        var resp = await _http.GetAsync(LedgerRange($"{BranchPath(storeId)}/ledger/pdf", from, to));
        await CashBankService.EnsureSuccessAsync(resp);
        var bytes = await resp.Content.ReadAsByteArrayAsync();
        return bytes.Length > 0 ? bytes : throw new InvalidOperationException("The server returned an empty PDF.");
    }

    public async Task<PartyStatementWhatsAppResult> SendLedgerWhatsAppAsync(string storeId, DateTime from, DateTime to)
    {
        var body = new PartyStatementWhatsAppRequest { From = $"{from:yyyy-MM-dd}", To = $"{to:yyyy-MM-dd}" };
        var resp = await _http.PostAsJsonAsync($"{BranchPath(storeId)}/ledger/whatsapp", body, WriteOpts);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<PartyStatementWhatsAppResult>>();
        return parsed?.Data ?? new PartyStatementWhatsAppResult();
    }

    public async Task<FranchiseOpeningBalance> GetOpeningBalanceAsync(string storeId)
    {
        var resp = await _http.GetAsync($"{BranchPath(storeId)}/opening-balance");
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<FranchiseOpeningBalance>>();
        return parsed?.Data ?? new FranchiseOpeningBalance();
    }

    public async Task SaveOpeningBalanceAsync(string storeId, FranchiseOpeningBalance balance)
    {
        var resp = await _http.PutAsJsonAsync($"{BranchPath(storeId)}/opening-balance", balance, WriteOpts);
        await CashBankService.EnsureSuccessAsync(resp);
    }

    public async Task<ApiResponse<FranchiseSaleCreateResult>> SettleBranchAsync(string storeId, SettleSaleRequest request, string? financialYearId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"franchise-sales/branches/{Uri.EscapeDataString(storeId)}/settle")
        {
            Content = JsonContent.Create(request, options: WriteOpts),
        };
        // The same FY header the report used, so the server settles the bills the user is looking at.
        if (!string.IsNullOrWhiteSpace(financialYearId))
            req.Headers.TryAddWithoutValidation(ReportHttp.FinancialYearHeader, financialYearId);
        var resp = await _http.SendAsync(req);
        return await ReadResponseAsync(resp);
    }

    // Parses the response, unwrapping the server's validation payload on failure so
    // the caller can show the exact offending field instead of a bare error.
    private static async Task<ApiResponse<FranchiseSaleCreateResult>> ReadResponseAsync(HttpResponseMessage resp)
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
                            string.IsNullOrWhiteSpace(d.Field) ? d.Message : $"{d.Field}: {d.Message}"));
                        message = $"{message} — {fields}";
                    }
                }
            }
            catch { /* non-JSON body */ }
            return new ApiResponse<FranchiseSaleCreateResult> { Success = false, Message = message, StatusCode = (int)resp.StatusCode };
        }

        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<FranchiseSaleCreateResult>>();
        if (parsed != null) { parsed.Success = true; return parsed; }
        return new ApiResponse<FranchiseSaleCreateResult> { Success = true, StatusCode = (int)resp.StatusCode };
    }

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
