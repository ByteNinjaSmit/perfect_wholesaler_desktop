using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class FinancialYearService : IFinancialYearService
{
    private readonly HttpClient _http;

    public FinancialYearService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<FinancialYear>> GetAllAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<FinancialYear>>>("financial-years");
        return resp?.Data ?? new List<FinancialYear>();
    }

    public async Task<ApiResponse<FinancialYear>> CreateAsync(FinancialYearRequest request)
    {
        var httpResp = await _http.PostAsJsonAsync("financial-years", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<FinancialYear>>()
               ?? new ApiResponse<FinancialYear> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<FinancialYear>> StartNewAsync(FinancialYearRequest request)
    {
        var httpResp = await _http.PostAsJsonAsync("financial-years/start-new", request);
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<FinancialYear>>()
               ?? new ApiResponse<FinancialYear> { Success = false, Message = "No response from server" };
    }

    public async Task<ApiResponse<FinancialYear>> CloseAsync(string id)
    {
        var httpResp = await _http.PostAsJsonAsync($"financial-years/{id}/close", new CloseFinancialYearRequest());
        return await httpResp.Content.ReadFromJsonAsync<ApiResponse<FinancialYear>>()
               ?? new ApiResponse<FinancialYear> { Success = false, Message = "No response from server" };
    }
}
