using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class CustomerService : ICustomerService
{
    private readonly HttpClient _http;

    public CustomerService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<Customer>> SearchAsync(string query)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<Customer>>>($"customers/search?q={Uri.EscapeDataString(query)}");
        return resp?.Data ?? new List<Customer>();
    }

    public async Task<Customer?> GetByIdAsync(int id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Customer>>($"customers/{id}");
        return resp?.Data;
    }

    public async Task<Customer?> GetByMobileAsync(string mobile)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Customer>>($"customers/mobile/{mobile}");
        return resp?.Data;
    }

    public async Task<PagedResponse<Customer>> GetAllAsync(int page = 1, int pageSize = 50)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<PagedResponse<Customer>>>($"customers?page={page}&pageSize={pageSize}");
        return resp?.Data ?? new PagedResponse<Customer>();
    }

    public async Task<ApiResponse<Customer>> CreateAsync(Customer customer)
    {
        var resp = await _http.PostAsJsonAsync("customers", customer);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<Customer>>() ?? new ApiResponse<Customer> { Success = false };
    }

    public async Task<ApiResponse<Customer>> UpdateAsync(Customer customer)
    {
        var resp = await _http.PutAsJsonAsync($"customers/{customer.Id}", customer);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<Customer>>() ?? new ApiResponse<Customer> { Success = false };
    }
}
