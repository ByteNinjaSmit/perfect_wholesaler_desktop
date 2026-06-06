using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IProductService
{
    Task<List<Product>> SearchAsync(string query);
    Task<Product?> GetByBarcodeAsync(string barcode);
    Task<Product?> GetByIdAsync(int id);
    Task<PagedResponse<Product>> GetAllAsync(int page = 1, int pageSize = 50);
    Task<ApiResponse<Product>> CreateAsync(Product product);
    Task<ApiResponse<Product>> UpdateAsync(Product product);
    Task<ApiResponse<bool>> DeleteAsync(int id);
}
