using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Stock reduction API (/stock-reductions). Head-office users only.</summary>
public interface IStockReductionService
{
    Task<StockAvailabilityReply> AvailabilityAsync(StockAvailabilityRequest request);
    Task<StockReductionEntry?> CreateAsync(CreateStockReductionRequest request);

    /// <summary>Null / empty filters are left off the query.</summary>
    Task<PagedResponse<StockReductionEntry>> ListAsync(string? locationType, string? locationId, string? status, int page, int limit);

    Task<StockReductionEntry?> GetByIdAsync(string id);
    Task<StockReductionEntry?> CancelAsync(string id, string reason);
}
