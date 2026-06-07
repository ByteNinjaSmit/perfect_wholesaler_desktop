using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class StoreService : IStoreService
{
    private readonly HttpClient _http;

    public StoreService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<Store>> GetAllAsync()
    {
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<Store>>("stores?limit=200&isActive=true");
        return resp?.Data ?? new List<Store>();
    }
}
