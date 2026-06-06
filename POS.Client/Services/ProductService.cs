using System.Net.Http;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class ProductService : IProductService
{
    private readonly HttpClient _http;

    public ProductService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<List<Product>> SearchAsync(string query)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<Product>>>($"products/search?q={Uri.EscapeDataString(query)}");
        return resp?.Data ?? new List<Product>();
    }

    public async Task<Product?> GetByBarcodeAsync(string barcode)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Product>>($"products/barcode/{Uri.EscapeDataString(barcode)}");
        return resp?.Data;
    }

    public async Task<Product?> GetByIdAsync(int id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<Product>>($"products/{id}");
        return resp?.Data;
    }

    public async Task<PagedResponse<Product>> GetAllAsync(int page = 1, int pageSize = 50)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<PagedResponse<Product>>>($"products?page={page}&pageSize={pageSize}");
        return resp?.Data ?? new PagedResponse<Product>();
    }

    public async Task<ApiResponse<Product>> CreateAsync(Product product)
    {
        var resp = await _http.PostAsJsonAsync("products", product);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<Product>>() ?? new ApiResponse<Product> { Success = false };
    }

    public async Task<ApiResponse<Product>> UpdateAsync(Product product)
    {
        var resp = await _http.PutAsJsonAsync($"products/{product.Id}", product);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<Product>>() ?? new ApiResponse<Product> { Success = false };
    }

    public async Task<ApiResponse<bool>> DeleteAsync(int id)
    {
        var resp = await _http.DeleteAsync($"products/{id}");
        return await resp.Content.ReadFromJsonAsync<ApiResponse<bool>>() ?? new ApiResponse<bool> { Success = false };
    }
}
