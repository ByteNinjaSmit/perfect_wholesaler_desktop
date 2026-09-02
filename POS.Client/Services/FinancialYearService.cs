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
}
