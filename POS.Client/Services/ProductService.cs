using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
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

    // ── Product Management (used by ProductViewModel) ──────────────────

    public async Task<PagedResponse<Product>> GetAllAsync(int page = 1, int pageSize = 50)
    {
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<BackendProductWithPricing>>(
            $"products?page={page}&limit={pageSize}");
        if (resp == null) return new PagedResponse<Product>();
        return new PagedResponse<Product>
        {
            Items      = resp.Data.Select(ProductMapper.ToProduct).ToList(),
            TotalCount = resp.Pagination.Total,
            Page       = resp.Pagination.Page,
            PageSize   = resp.Pagination.Limit,
        };
    }

    public async Task<List<Product>> SearchAsync(string query)
    {
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<BackendProductWithPricing>>(
            $"products?search={Uri.EscapeDataString(query)}&limit=100");
        return resp?.Data?.Select(ProductMapper.ToProduct).ToList() ?? new List<Product>();
    }

    public async Task<Product?> GetByIdAsync(string id)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<BackendProductWithPricing>>($"products/{id}");
        return resp?.Data != null ? ProductMapper.ToProduct(resp.Data) : null;
    }

    public async Task<ApiResponse<Product>> CreateAsync(Product product)
    {
        var body    = ProductMapper.ToCreateRequest(product);
        var httpResp = await _http.PostAsJsonAsync("products", body);
        var result   = await httpResp.Content.ReadFromJsonAsync<ApiResponse<BackendProductWithPricing>>();
        if (result == null) return new ApiResponse<Product> { Success = false, Message = "No response from server" };
        return new ApiResponse<Product>
        {
            Success = result.Success,
            Message = result.Message,
            Data    = result.Data != null ? ProductMapper.ToProduct(result.Data) : null,
        };
    }

    public async Task<ApiResponse<Product>> UpdateAsync(Product product)
    {
        var body     = ProductMapper.ToUpdateRequest(product);
        var httpResp = await _http.PatchAsJsonAsync($"products/{product.Id}", body);
        var result   = await httpResp.Content.ReadFromJsonAsync<ApiResponse<BackendProductWithPricing>>();
        if (result == null) return new ApiResponse<Product> { Success = false, Message = "No response from server" };
        return new ApiResponse<Product>
        {
            Success = result.Success,
            Message = result.Message,
            Data    = result.Data != null ? ProductMapper.ToProduct(result.Data) : null,
        };
    }

    public async Task<ApiResponse<bool>> DeleteAsync(string id)
    {
        // Backend has no DELETE; soft-delete via PATCH isActive=false
        var httpResp = await _http.PatchAsJsonAsync($"products/{id}", new { isActive = false });
        var result   = await httpResp.Content.ReadFromJsonAsync<ApiResponse<BackendProductWithPricing>>();
        return new ApiResponse<bool>
        {
            Success = result?.Success ?? false,
            Message = result?.Message ?? "Request failed",
            Data    = result?.Success ?? false,
        };
    }

    // ── Categories ─────────────────────────────────────────────────────

    public async Task<List<Category>> GetCategoriesAsync()
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<BackendCategoryDto>>>("products/categories/list");
        return resp?.Data?.Select(c => new Category { Id = c.Id, Name = c.Name }).ToList()
               ?? new List<Category>();
    }

    public async Task<ApiResponse<Category>> CreateCategoryAsync(string name)
    {
        var httpResp = await _http.PostAsJsonAsync("products/categories", new { name });
        var result   = await httpResp.Content.ReadFromJsonAsync<ApiResponse<BackendCategoryDto>>();
        if (result == null) return new ApiResponse<Category> { Success = false, Message = "No response from server" };
        return new ApiResponse<Category>
        {
            Success = result.Success,
            Message = result.Message,
            Data    = result.Data != null ? new Category { Id = result.Data.Id, Name = result.Data.Name } : null,
        };
    }

    // ── Barcode lookup (dedicated exact-match endpoint) ────────────────

    /// <summary>
    /// Exact, business-scoped barcode match via GET /products/barcode/:barcode.
    /// Server replies data = { product, pricing } on a hit and data = null (HTTP 200) on a miss.
    /// </summary>
    public async Task<Product?> GetByBarcodeAsync(string barcode)
    {
        var code = barcode?.Trim();
        if (string.IsNullOrEmpty(code)) return null;

        var resp = await _http.GetFromJsonAsync<ApiResponse<BackendProductWithPricing>>(
            $"products/barcode/{Uri.EscapeDataString(code)}");
        return resp?.Data?.Product is { Id.Length: > 0 }
            ? ProductMapper.ToProduct(resp.Data)
            : null;
    }

    // ── Store-scoped inventory lookups (used by Sales / Purchase) ──────

    public async Task<StoreProductLookup?> GetFromStoreByBarcodeAsync(string storeId, string barcode)
    {
        var resp = await _http.GetFromJsonAsync<ApiResponse<StoreProductLookup>>(
            $"inventory/store/{Uri.EscapeDataString(storeId)}/barcode/{Uri.EscapeDataString(barcode)}");
        return resp?.Data;
    }

    public async Task<List<InventoryBatch>> GetProductBatchesAsync(string productId, string? storeId = null)
    {
        var url = $"inventory/product-batches?productId={Uri.EscapeDataString(productId)}";
        if (!string.IsNullOrEmpty(storeId))
            url += $"&storeId={Uri.EscapeDataString(storeId)}";
        var resp = await _http.GetFromJsonAsync<ApiResponse<List<InventoryBatch>>>(url);
        return resp?.Data ?? new List<InventoryBatch>();
    }

    public async Task<List<StoreProductLookup>> SearchInStoreAsync(string storeId, string query, int limit = 10, CancellationToken ct = default)
    {
        var resp = await _http.GetFromJsonAsync<PaginatedApiResponse<StoreInventorySearchItem>>(
            $"inventory/store/{Uri.EscapeDataString(storeId)}?search={Uri.EscapeDataString(query)}&limit={limit}", ct);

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
            Pricing      = item.Pricing,
        }).ToList();
    }
}

file class StoreInventorySearchItem
{
    [System.Text.Json.Serialization.JsonPropertyName("productId")]
    public StoreProductInfo? ProductId { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("availableQty")]
    public decimal AvailableQty { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("pricing")]
    public StoreProductPricing? Pricing { get; set; }
}
