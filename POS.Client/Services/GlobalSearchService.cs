using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class GlobalSearchService : IGlobalSearchService
{
    private readonly HttpClient _http;

    public GlobalSearchService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<GlobalSearchResponse> SearchAsync(string query, int limit, CancellationToken ct = default)
    {
        var url = HttpQuery.Build(GlobalSearchConstants.Endpoint, new Dictionary<string, object?>
        {
            [GlobalSearchConstants.QueryParam] = query,
            [GlobalSearchConstants.LimitParam] = limit,
        });

        var resp = await _http.GetAsync(url, ct);
        await CashBankService.EnsureSuccessAsync(resp);
        var parsed = await resp.Content.ReadFromJsonAsync<ApiResponse<GlobalSearchResponse>>(cancellationToken: ct);
        return parsed?.Data ?? new GlobalSearchResponse();
    }
}
