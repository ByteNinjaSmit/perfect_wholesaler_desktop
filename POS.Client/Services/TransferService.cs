using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class TransferService : ITransferService
{
    private readonly HttpClient _http;

    public TransferService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<Warehouse?> GetWarehouseAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Warehouse>>("warehouse");
        return resp?.Data;
    }

    public async Task<PagedResponse<TransferListItem>> GetTransfersAsync(
        string? status = null,
        string? search = null,
        int page = 1,
        int limit = 30)
    {
        var query = new List<string> { $"page={page}", $"limit={limit}" };
        if (!string.IsNullOrWhiteSpace(status)) query.Add($"status={Uri.EscapeDataString(status)}");
        if (!string.IsNullOrWhiteSpace(search)) query.Add($"search={Uri.EscapeDataString(search.Trim())}");

        var url = $"transfers?{string.Join("&", query)}";
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<TransferListItem>>(url);

        return new PagedResponse<TransferListItem>
        {
            Items      = resp?.Data ?? new List<TransferListItem>(),
            TotalCount = resp?.Pagination.Total ?? 0,
            Page       = resp?.Pagination.Page ?? page,
            PageSize   = resp?.Pagination.Limit ?? limit,
        };
    }

    public async Task<TransferDetail?> GetTransferByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<TransferDetail>>(
            $"transfers/{Uri.EscapeDataString(id)}");
        return resp?.Data;
    }

    public async Task<TransferCreateResult> CreateTransferAsync(CreateTransferRequest request)
    {
        var resp = await _http.PostAsJsonAsync("transfers", request);
        await EnsureSuccessAsync(resp);

        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<TransferCreateResult>>();
        return parsed?.Data ?? new TransferCreateResult();
    }

    public async Task DispatchTransferAsync(string id) => await PatchActionAsync(id, "dispatch");
    public async Task CompleteTransferAsync(string id) => await PatchActionAsync(id, "complete");
    public async Task CancelTransferAsync(string id)   => await PatchActionAsync(id, "cancel");

    public async Task ReturnTransferAsync(string id, string reason)
    {
        var resp = await _http.PatchAsJsonAsync(
            $"transfers/{Uri.EscapeDataString(id)}/return", new ReturnTransferRequest { Reason = reason });
        await EnsureSuccessAsync(resp);
    }

    private async Task PatchActionAsync(string id, string action)
    {
        var resp = await _http.PatchAsync($"transfers/{Uri.EscapeDataString(id)}/{action}", null);
        await EnsureSuccessAsync(resp);
    }

    // Surface the backend's message on any non-2xx so the VM can show it verbatim.
    private static async Task EnsureSuccessAsync(HttpResponseMessage resp)
    {
        if (resp.IsSuccessStatusCode) return;

        var raw = await resp.Content.ReadAsStringAsync();
        var message = $"Server returned {(int)resp.StatusCode}.";
        try
        {
            var err = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object>>(raw);
            if (!string.IsNullOrWhiteSpace(err?.Message)) message = err!.Message;
        }
        catch { /* non-JSON body — keep generic message */ }

        throw new HttpRequestException(message);
    }
}
