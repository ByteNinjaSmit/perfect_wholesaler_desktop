using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;

namespace POS.Client.Services;

/// <summary>
/// Reads API envelopes so that a failed call always throws with the server's own message
/// (<see cref="ApiException"/>) and a failure can never look like an empty list.
/// </summary>
internal static class ApiReader
{
    public static async Task<T> DataAsync<T>(HttpResponseMessage response) where T : class
    {
        await CashBankService.EnsureSuccessAsync(response);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<T>>();
        return body?.Data ?? throw new HttpRequestException("The server sent an empty reply.");
    }

    public static async Task<T> GetAsync<T>(HttpClient http, string url) where T : class =>
        await DataAsync<T>(await http.GetAsync(url));

    public static async Task<PagedResponse<T>> GetPageAsync<T>(HttpClient http, string url, int page, int limit)
    {
        var response = await http.GetAsync(url);
        await CashBankService.EnsureSuccessAsync(response);
        var body = await response.Content.ReadFromJsonAsync<PaginatedApiResponse<T>>()
                   ?? throw new HttpRequestException("The server sent an empty reply.");
        return new PagedResponse<T>
        {
            Items = body.Data,
            TotalCount = body.Pagination.Total,
            Page = body.Pagination.Page > 0 ? body.Pagination.Page : page,
            PageSize = body.Pagination.Limit > 0 ? body.Pagination.Limit : limit,
        };
    }
}
