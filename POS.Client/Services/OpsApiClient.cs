using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Helpers;

namespace POS.Client.Services;

/// <summary>
/// Thin wrapper over the authenticated "POS" HttpClient shared by the Business Operations
/// services (other income, inventory loss, stock audit, branch requests): consistent
/// error surfacing (backend message verbatim) and paged-response mapping.
/// </summary>
public sealed class OpsApiClient
{
    private readonly HttpClient _http;

    public OpsApiClient(IHttpClientFactory factory) => _http = factory.CreateClient("POS");

    public async Task<TRes?> PostAsync<TRes>(string path, object body)
    {
        var resp = await _http.PostAsJsonAsync(path, body);
        await CashBankService.EnsureSuccessAsync(resp);
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<TRes>>())!.Data;
    }

    public async Task<TRes?> PatchAsync<TRes>(string path, object? body = null)
    {
        var resp = body == null
            ? await _http.PatchAsync(path, null)
            : await _http.PatchAsJsonAsync(path, body);
        await CashBankService.EnsureSuccessAsync(resp);
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<TRes>>())!.Data;
    }

    public async Task<TRes?> GetAsync<TRes>(string path, Dictionary<string, object?>? query = null)
    {
        var resp = await _http.GetAsync(query == null ? path : HttpQuery.Build(path, query));
        await CashBankService.EnsureSuccessAsync(resp);
        return (await resp.Content.ReadFromJsonAsync<ApiResponse<TRes>>())!.Data;
    }

    public async Task<PagedResponse<T>> GetPagedAsync<T>(
        string path, Dictionary<string, object?> query, int page, int limit)
    {
        query["page"] = page;
        query["limit"] = limit;
        var resp = await _http.GetAsync(HttpQuery.Build(path, query));
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<PaginatedApiResponse<T>>();
        return new PagedResponse<T>
        {
            Items = parsed?.Data ?? new List<T>(),
            TotalCount = parsed?.Pagination.Total ?? 0,
            Page = parsed?.Pagination.Page ?? page,
            PageSize = parsed?.Pagination.Limit ?? limit,
        };
    }
}
