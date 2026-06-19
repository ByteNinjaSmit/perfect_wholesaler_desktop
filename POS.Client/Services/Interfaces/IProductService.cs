using System.Threading;
using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IProductService
{
    Task<List<Product>> SearchAsync(string query);
    Task<Product?> GetByBarcodeAsync(string barcode);
    Task<Product?> GetByIdAsync(string id);
    Task<PagedResponse<Product>> GetAllAsync(int page = 1, int pageSize = 50);
    Task<ApiResponse<Product>> CreateAsync(Product product);
    Task<ApiResponse<Product>> UpdateAsync(Product product);
    Task<ApiResponse<bool>> DeleteAsync(string id);

    // Category list for product form
    Task<List<Category>> GetCategoriesAsync();
    Task<ApiResponse<Category>> CreateCategoryAsync(string name);

    // Store-scoped inventory lookup for POS sale modal
    Task<StoreProductLookup?> GetFromStoreByBarcodeAsync(string storeId, string barcode);
    Task<List<StoreProductLookup>> SearchInStoreAsync(string storeId, string query, int limit = 10, CancellationToken ct = default);

    // Batch-level pricing lookup — storeId=null → WarehouseBatch, storeId set → StoreBatch
    Task<List<InventoryBatch>> GetProductBatchesAsync(string productId, string? storeId = null);
}
