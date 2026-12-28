using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class CashExchangeService : ICashExchangeService
{
    private const string Root = "cash-exchanges";
    private readonly HttpClient _http;

    public CashExchangeService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<CashExchange?> CreateAsync(CreateExchangeRequest request)
    {
        var resp = await _http.PostAsJsonAsync(Root, request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<CashExchange>>();
        return parsed?.Data;
    }

    public Task<PagedResponse<CashExchange>> ListAsync(CashExchangeQuery query, int page = 1, int limit = 30)
    {
        var url = HttpQuery.Build(Root, new Dictionary<string, object?>
        {
            ["page"] = page,
            ["limit"] = limit,
            ["storeId"] = query.StoreId,
            ["direction"] = query.Direction,
            ["status"] = query.Status,
            ["search"] = query.Search,
            ["dateFrom"] = query.DateFrom,
            ["dateTo"] = query.DateTo,
        });
        return ApiReader.GetPageAsync<CashExchange>(_http, url, page, limit);
    }

    public Task<CashExchangeSummary> GetSummaryAsync(string? storeId, string? dateFrom, string? dateTo) =>
        ApiReader.GetAsync<CashExchangeSummary>(_http, HttpQuery.Build($"{Root}/summary", new Dictionary<string, object?>
        {
            ["storeId"] = storeId,
            ["dateFrom"] = dateFrom,
            ["dateTo"] = dateTo,
        }));

    public Task<CashExchangeAccounts> GetAccountsAsync(string? storeId) =>
        ApiReader.GetAsync<CashExchangeAccounts>(_http,
            HttpQuery.Build($"{Root}/accounts", new Dictionary<string, object?> { ["storeId"] = storeId }));

    public async Task CancelAsync(string id, string reason)
    {
        var resp = await _http.PostAsJsonAsync($"{Root}/{Uri.EscapeDataString(id)}/cancel",
            new CancelExchangeRequest { Reason = reason });
        await CashBankService.EnsureSuccessAsync(resp);
    }

    public async Task<CashExchange?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<CashExchange>>(
            $"{Root}/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }
}
