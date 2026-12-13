using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Opening stock API (/opening-stock). Head-office users only.</summary>
public interface IOpeningStockService
{
    Task<OpeningStockPreview> PreviewAsync(OpeningStockPreviewRequest request);
    Task<OpeningStockEntry?> CreateAsync(CreateOpeningStockRequest request);

    /// <summary>Null / empty filters are left off the query.</summary>
    Task<PagedResponse<OpeningStockEntry>> ListAsync(string? locationType, string? locationId, string? status, int page, int limit);

    Task<OpeningStockEntry?> GetByIdAsync(string id);
    Task<OpeningStockEntry?> CancelAsync(string id, string reason);
}
