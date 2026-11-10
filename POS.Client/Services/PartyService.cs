using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class PartyService : IPartyService
{
    private readonly HttpClient _http;

    public PartyService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<PagedResponse<Party>> GetAllAsync(int page = 1, int pageSize = 50, string? search = null, string? type = null)
    {
        var url = $"parties?page={page}&limit={pageSize}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search)}";
        if (!string.IsNullOrWhiteSpace(type)) url += $"&type={Uri.EscapeDataString(type)}";

        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<Party>>(url);
        if (resp == null) return new PagedResponse<Party>();

        await ApplyLedgerBalancesAsync(resp.Data);

        return new PagedResponse<Party>
        {
            Items      = resp.Data,
            TotalCount = resp.Pagination.Total,
            Page       = resp.Pagination.Page,
            PageSize   = resp.Pagination.Limit,
        };
    }

    // The list's Balance column must show what is actually owed, not the static
    // opening seed. Falls back to the opening balance if the ledger is unreachable.
    private async Task ApplyLedgerBalancesAsync(IEnumerable<Party> parties)
    {
        var list = parties.ToList();
        foreach (var p in list) p.LedgerBalance = p.OpeningBalance;
        try
        {
            var resp = await _http.GetFromJsonAsync<ApiResponse<List<LedgerBalanceRow>>>("ledger/parties");
            var byId = (resp?.Data ?? new List<LedgerBalanceRow>()).ToDictionary(r => r.PartyId, r => r.Balance);
            foreach (var p in list)
                if (byId.TryGetValue(p.Id, out var bal)) p.LedgerBalance = bal;
        }
        catch (HttpRequestException) { /* keep opening-balance fallback */ }
    }

    private sealed class LedgerBalanceRow
    {
        [System.Text.Json.Serialization.JsonPropertyName("partyId")]  public string PartyId { get; set; } = string.Empty;
        [System.Text.Json.Serialization.JsonPropertyName("balance")]  public decimal Balance { get; set; }
    }

    public async Task<Party?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Party>>($"parties/{id}");
        return resp?.Data;
    }

    public async Task<ApiResponse<Party>> CreateAsync(Party party)
    {
        var httpResp = await _http.PostAsJsonAsync("parties", party);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Party>>()
               ?? new ApiResponse<Party> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<Party>> UpdateAsync(Party party)
    {
        var httpResp = await _http.PatchAsJsonAsync($"parties/{party.Id}", party);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Party>>()
               ?? new ApiResponse<Party> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<bool>> DeleteAsync(string id)
    {
        // Backend has no DELETE; soft-delete via PATCH isActive=false
        var httpResp = await _http.PatchAsJsonAsync($"parties/{id}", new { isActive = false });
        var result   = await httpResp.Content.ReadFromJsonAsync<ApiResponse<Party>>();
        return new ApiResponse<bool>
        {
            Success = result?.Success ?? false,
            Message = result?.Message ?? "Request failed",
            Data    = result?.Success ?? false,
        };
    }
}
