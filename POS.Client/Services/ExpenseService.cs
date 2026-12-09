using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class ExpenseService : IExpenseService
{
    /// <summary>Server `period` value meaning lifetime figures.</summary>
    private const string ExpensePeriodAll = "all";

    private readonly HttpClient _http;

    public ExpenseService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<ExpenseSummary> GetSummaryAsync(string? storeId = null, DateRange? range = null)
    {
        var url = HttpQuery.Build("expenses/summary", new Dictionary<string, object?>
        {
            ["storeId"] = storeId,
            ["dateFrom"] = range?.FromParam,
            ["dateTo"] = range?.ToParam,
            // No range = lifetime figures (the server would otherwise default to the current month).
            ["period"] = range == null ? ExpensePeriodAll : null,
        });
        try
        {
            var resp = await _http.GetFromJsonAsync<ApiResponse<ExpenseSummary>>(url);
            return resp?.Data ?? new ExpenseSummary();
        }
        catch
        {
            return new ExpenseSummary();
        }
    }

    public async Task<PaginatedApiResponse<ExpenseAccount>> GetAccountsAsync(
        string? storeId = null, string? status = null, string? search = null,
        bool activeOnly = true, int page = 1, int limit = 100, DateRange? range = null)
    {
        var url = HttpQuery.Build("expenses/accounts", new Dictionary<string, object?>
        {
            ["storeId"] = storeId,
            ["status"] = status,
            ["search"] = search,
            ["isActive"] = activeOnly ? "true" : null,
            ["page"] = page,
            ["limit"] = limit,
            ["dateFrom"] = range?.FromParam,
            ["dateTo"] = range?.ToParam,
        });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<ExpenseAccount>>(url);
        return resp ?? new PaginatedApiResponse<ExpenseAccount>();
    }

    public async Task<ExpenseAccount?> GetAccountAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<ExpenseAccount>>(
            $"expenses/accounts/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<ExpenseAccount?> CreateAccountAsync(CreateExpenseAccountRequest request)
    {
        var resp = await _http.PostAsJsonAsync("expenses/accounts", request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<ExpenseAccount>>();
        return parsed?.Data;
    }

    public async Task<ExpenseAccount?> UpdateAccountAsync(string id, UpdateExpenseAccountRequest request)
    {
        var resp = await _http.PatchAsJsonAsync($"expenses/accounts/{Uri.EscapeDataString(id)}", request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<ExpenseAccount>>();
        return parsed?.Data;
    }

    public async Task DeleteAccountAsync(string id)
    {
        var resp = await _http.DeleteAsync($"expenses/accounts/{Uri.EscapeDataString(id)}");
        await CashBankService.EnsureSuccessAsync(resp);
    }

    public async Task<PaginatedApiResponse<ExpenseEntry>> GetEntriesAsync(string accountId, int page = 1, int limit = 100)
    {
        var url = HttpQuery.Build($"expenses/accounts/{Uri.EscapeDataString(accountId)}/entries",
            new Dictionary<string, object?> { ["page"] = page, ["limit"] = limit });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<ExpenseEntry>>(url);
        return resp ?? new PaginatedApiResponse<ExpenseEntry>();
    }

    public async Task<ExpenseEntry?> CreateEntryAsync(string accountId, CreateExpenseEntryRequest request)
    {
        var resp = await _http.PostAsJsonAsync(
            $"expenses/accounts/{Uri.EscapeDataString(accountId)}/entries", request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<ExpenseEntry>>();
        return parsed?.Data;
    }

    public async Task DeleteEntryAsync(string entryId)
    {
        var resp = await _http.DeleteAsync($"expenses/entries/{Uri.EscapeDataString(entryId)}");
        await CashBankService.EnsureSuccessAsync(resp);
    }

    public async Task<PaginatedApiResponse<ExpenseSettlement>> GetSettlementsAsync(string accountId, int page = 1, int limit = 100)
    {
        var url = HttpQuery.Build($"expenses/accounts/{Uri.EscapeDataString(accountId)}/settlements",
            new Dictionary<string, object?> { ["page"] = page, ["limit"] = limit });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<ExpenseSettlement>>(url);
        return resp ?? new PaginatedApiResponse<ExpenseSettlement>();
    }

    public async Task<ExpenseSettlement?> CreateSettlementAsync(string accountId, CreateSettlementRequest request)
    {
        var resp = await _http.PostAsJsonAsync(
            $"expenses/accounts/{Uri.EscapeDataString(accountId)}/settlements", request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<ExpenseSettlement>>();
        return parsed?.Data;
    }

    public async Task<ExchangeInvoicePreview?> PreviewExchangeInvoiceAsync(string accountId, string invoiceNo)
    {
        var url = HttpQuery.Build($"expenses/accounts/{Uri.EscapeDataString(accountId)}/exchange-invoice",
            new Dictionary<string, object?> { ["invoiceNo"] = invoiceNo });
        var resp = await _http.GetAsync(url);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<ExchangeInvoicePreview>>();
        return parsed?.Data;
    }
}
