using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

public interface IStoreService
{
    /// <summary>Active stores for dropdowns (name + id). Kept for existing callers.</summary>
    Task<List<Store>> GetAllAsync();

    /// <summary>Same as <see cref="GetAllAsync()"/>, cancellable (offline billing cache).</summary>
    Task<List<Store>> GetAllAsync(CancellationToken ct);

    /// <summary>Paged store list for the settings management screen.</summary>
    Task<PagedResponse<Store>> GetPagedAsync(int page = 1, int pageSize = 50, string? search = null, bool? isActive = null);

    Task<ApiResponse<Store>> CreateAsync(StoreRequest request);
    Task<ApiResponse<Store>> UpdateAsync(string id, StoreRequest request);
    Task<ApiResponse<Store>> SetActiveAsync(string id, bool isActive);
}
