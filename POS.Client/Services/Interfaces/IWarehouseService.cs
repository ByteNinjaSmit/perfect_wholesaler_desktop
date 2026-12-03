using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IWarehouseService
{
    Task<Warehouse?> GetAsync();

    /// <summary>Same as <see cref="GetAsync()"/>, cancellable (offline billing cache).</summary>
    Task<Warehouse?> GetAsync(CancellationToken ct);
    Task<ApiResponse<Warehouse>> CreateAsync(WarehouseRequest request);
    Task<ApiResponse<Warehouse>> UpdateAsync(WarehouseRequest request);
}
