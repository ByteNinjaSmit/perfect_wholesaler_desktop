using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class CashBankService : ICashBankService
{
    private readonly HttpClient _http;

    public CashBankService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<Account>> GetAccountsAsync(string? storeId = null)
    {
        try
        {
            return await GetAccountsOrThrowAsync(storeId, CancellationToken.None);
        }
        catch
        {
            // Non-fatal for the payment dialog: falls back to method-only splits.
            return new List<Account>();
        }
    }

    public Task<List<Account>> GetAccountsOrThrowAsync(string? storeId, CancellationToken ct) =>
        FetchAccountsAsync(new AccountListFilter(storeId), ct);

    public async Task<List<Account>> ListAccountsAsync(AccountListFilter filter)
    {
        try { return await FetchAccountsAsync(filter, CancellationToken.None); }
        catch { return new List<Account>(); }
    }

    private async Task<List<Account>> FetchAccountsAsync(AccountListFilter filter, CancellationToken ct)
    {
        var url = HttpQuery.Build("cash-bank/accounts", OwnerQuery(filter, new() { ["isActive"] = "true" }));

        var resp = await _http.GetFromJsonAsync<ApiResponse<List<Account>>>(url, ct);
        return resp?.Data ?? new List<Account>();
    }

    private static Dictionary<string, object?> OwnerQuery(AccountListFilter filter, Dictionary<string, object?> query)
    {
        query["storeId"] = filter.StoreId;
        query["owner"] = filter.Owner;
        query["strict"] = filter.StrictStore ? "true" : null;
        return query;
    }

    public async Task<CashBankSummary> GetSummaryAsync(AccountListFilter filter)
    {
        var url = HttpQuery.Build("cash-bank/summary", OwnerQuery(filter, new()));
        var resp = await _http.GetFromJsonAsync<ApiResponse<CashBankSummary>>(url);
        return resp?.Data ?? new CashBankSummary();
    }

    public async Task<Account?> CreateAccountAsync(CreateAccountRequest request)
    {
        var resp = await _http.PostAsJsonAsync("cash-bank/accounts", request);
        await EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<Account>>();
        return parsed?.Data;
    }

    public async Task<Account?> UpdateAccountAsync(string id, UpdateAccountRequest request)
    {
        var resp = await _http.PatchAsJsonAsync($"cash-bank/accounts/{Uri.EscapeDataString(id)}", request);
        await EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<Account>>();
        return parsed?.Data;
    }

    public async Task DeleteAccountAsync(string id)
    {
        var resp = await _http.DeleteAsync($"cash-bank/accounts/{Uri.EscapeDataString(id)}");
        await EnsureSuccessAsync(resp);
    }

    public async Task AdjustAsync(string id, AdjustMoneyRequest request)
    {
        var resp = await _http.PostAsJsonAsync($"cash-bank/accounts/{Uri.EscapeDataString(id)}/adjust", request);
        await EnsureSuccessAsync(resp);
    }

    public async Task TransferAsync(TransferRequest request)
    {
        var resp = await _http.PostAsJsonAsync("cash-bank/transfer", request);
        await EnsureSuccessAsync(resp);
    }

    public async Task<AccountStatementResponse?> GetStatementAsync(
        string id, string? startDate = null, string? endDate = null, int page = 1, int limit = 50)
    {
        var url = HttpQuery.Build($"cash-bank/accounts/{Uri.EscapeDataString(id)}/statement",
            new Dictionary<string, object?>
            {
                ["page"] = page,
                ["limit"] = limit,
                ["startDate"] = startDate,
                ["endDate"] = endDate,
            });
        var resp = await _http.GetFromJsonAsync<ApiResponse<AccountStatementResponse>>(url);
        return resp?.Data;
    }

    // Surface the backend's message on any non-2xx so callers can show it verbatim.
    internal static async Task EnsureSuccessAsync(HttpResponseMessage resp)
    {
        if (resp.IsSuccessStatusCode) return;

        var raw = await resp.Content.ReadAsStringAsync();
        var message = $"Server returned {(int)resp.StatusCode}.";
        string? code = null;
        System.Text.Json.JsonElement? details = null;
        try
        {
            var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
            if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
            code = err?.Code;
            details = err?.RawDetails;
        }
        catch { /* non-JSON body — keep generic message */ }

        throw new ApiException(message, resp.StatusCode, code, details);
    }
}
