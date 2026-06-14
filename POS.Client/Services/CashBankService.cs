using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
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
        var url = "cash-bank/accounts?isActive=true";
        if (!string.IsNullOrWhiteSpace(storeId))
            url += $"&storeId={storeId}";

        try
        {
            var resp = await _http.GetFromJsonAsync<ApiResponse<List<Account>>>(url);
            return resp?.Data ?? new List<Account>();
        }
        catch
        {
            // Non-fatal: payment dialog falls back to method-only splits.
            return new List<Account>();
        }
    }
}
