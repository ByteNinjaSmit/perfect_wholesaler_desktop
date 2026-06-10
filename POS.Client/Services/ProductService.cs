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

    // Store-scoped: exact barcode match via inventory endpoint
    public async Task<StoreProductLookup?> GetFromStoreByBarcodeAsync(string storeId, string barcode)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<StoreProductLookup>>(
            $"inventory/store/{Uri.EscapeDataString(storeId)}/barcode/{Uri.EscapeDataString(barcode)}");
        return resp?.Data;
    }

    // Batch pricing lookup — no storeId → WarehouseBatch, with storeId → StoreBatch
    public async Task<List<InventoryBatch>> GetProductBatchesAsync(string productId, string? storeId = null)
    {
        var url = $"inventory/product-batches?productId={Uri.EscapeDataString(productId)}";
        if (!string.IsNullOrEmpty(storeId))
            url += $"&storeId={Uri.EscapeDataString(storeId)}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<InventoryBatch>>>(url);
        return resp?.Data ?? new List<InventoryBatch>();
    }

    // Store-scoped: text/name search via inventory list endpoint
    public async Task<List<StoreProductLookup>> SearchInStoreAsync(string storeId, string query, int limit = 10)
    {
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<StoreInventorySearchItem>>(
            $"inventory/store/{Uri.EscapeDataString(storeId)}?search={Uri.EscapeDataString(query)}&limit={limit}");

        if (resp?.Data == null) return new List<StoreProductLookup>();

        return resp.Data.Select(item => new StoreProductLookup
        {
            Product = item.ProductId == null ? null : new StoreProductInfo
            {
                Id      = item.ProductId.Id,
                Name    = item.ProductId.Name,
                Barcode = item.ProductId.Barcode,
                Unit    = item.ProductId.Unit,
                GstPercent = item.ProductId.GstPercent,
            },
            AvailableQty = item.AvailableQty,
            Pricing = item.Pricing,
        }).ToList();
    }
}

// Matches the enriched inventory item returned by GET /inventory/store/:storeId
file class StoreInventorySearchItem
{
    [System.Text.Json.Serialization.JsonPropertyName("productId")]
    public StoreProductInfo? ProductId { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("availableQty")]
    public decimal AvailableQty { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("pricing")]
    public StoreProductPricing? Pricing { get; set; }
}
