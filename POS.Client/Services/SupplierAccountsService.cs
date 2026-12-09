using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class SupplierAccountsService : ISupplierAccountsService
{
    private const string AccountsPath = "ledger/suppliers/accounts";
    private readonly HttpClient _http;

    public SupplierAccountsService(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    // The ledger endpoints read the Purchase list's filters (startDate/endDate with time, search, storeId).
    public async Task<SupplierAccountsDto> GetAccountsAsync(ReportQuery query)
    {
        var parsed = await GetAsync<SupplierAccountsDto>(AccountsPath.AppendCommonFilters(query, "startDate", "endDate", dateWithTime: true), query.FinancialYearId);
        return parsed ?? new SupplierAccountsDto();
    }

    public async Task<SupplierPaymentsDto> GetPaymentsAsync(string supplierId, ReportQuery query)
    {
        var url = $"ledger/suppliers/{Uri.EscapeDataString(supplierId)}/payments".AppendCommonFilters(query, "startDate", "endDate", dateWithTime: true);
        return await GetAsync<SupplierPaymentsDto>(url, query.FinancialYearId) ?? new SupplierPaymentsDto();
    }

    /// <summary>GET with the FY header; a server error is thrown (so the screen can show it) instead of reading as "no data".</summary>
    private async Task<T?> GetAsync<T>(string url, string? financialYearId) where T : class
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(financialYearId))
            req.Headers.TryAddWithoutValidation(ReportHttp.FinancialYearHeader, financialYearId);
        using var resp = await _http.SendAsync(req);
        await CashBankService.EnsureSuccessAsync(resp);
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<T>>())?.Data;
    }
}
