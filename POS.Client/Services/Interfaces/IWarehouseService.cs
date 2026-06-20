using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IWarehouseService
{
    Task<Warehouse?> GetAsync();
    Task<ApiResponse<Warehouse>> CreateAsync(WarehouseRequest request);
    Task<ApiResponse<Warehouse>> UpdateAsync(WarehouseRequest request);
}
