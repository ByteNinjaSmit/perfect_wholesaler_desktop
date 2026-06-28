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
    private readonly HttpClient _http;

    public CashExchangeService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<CashExchange?> CreateAsync(CreateExchangeRequest request)
    {
        var resp = await _http.PostAsJsonAsync("cash-exchanges", request);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<CashExchange>>();
        return parsed?.Data;
    }

    public async Task<PagedResponse<CashExchange>> ListAsync(
        string? storeId = null, string? direction = null, int page = 1, int limit = 30)
    {
        var url = HttpQuery.Build("cash-exchanges", new Dictionary<string, object?>
        {
            ["page"] = page,
            ["limit"] = limit,
            ["storeId"] = storeId,
            ["direction"] = direction,
        });
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<CashExchange>>(url);
        return new PagedResponse<CashExchange>
        {
            Items = resp?.Data ?? new List<CashExchange>(),
            TotalCount = resp?.Pagination.Total ?? 0,
            Page = resp?.Pagination.Page ?? page,
            PageSize = resp?.Pagination.Limit ?? limit,
        };
    }

    public async Task<CashExchange?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<CashExchange>>(
            $"cash-exchanges/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }
}
