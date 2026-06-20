using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class BusinessService : IBusinessService
{
    private readonly HttpClient _http;

    public BusinessService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<Business?> GetAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Business>>("business");
        return resp?.Data;
    }

    public async Task<ApiResponse<Business>> UpdateAsync(BusinessUpdateRequest request)
    {
        var httpResp = await _http.PatchAsJsonAsync("business", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<Business>>()
               ?? new ApiResponse<Business> { Success = false, Message = "No response from server" };
    }
}
