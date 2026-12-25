using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public sealed class StockReductionService : IStockReductionService
{
    private const string Path = "stock-reductions";
    private readonly OpsApiClient _api;

    public StockReductionService(OpsApiClient api) => _api = api;

    private static string Item(string id) => $"{Path}/{Uri.EscapeDataString(id)}";

    public async Task<StockAvailabilityReply> AvailabilityAsync(StockAvailabilityRequest request) =>
        await _api.PostAsync<StockAvailabilityReply>($"{Path}/availability", request) ?? new StockAvailabilityReply();

    public Task<StockReductionEntry?> CreateAsync(CreateStockReductionRequest request) =>
        _api.PostAsync<StockReductionEntry>(Path, request);

    public Task<PagedResponse<StockReductionEntry>> ListAsync(
        string? locationType, string? locationId, string? status, int page, int limit) =>
        _api.GetPagedAsync<StockReductionEntry>(Path,
            new Dictionary<string, object?>
            {
                ["locationType"] = locationType,
                ["locationId"] = locationId,
                ["status"] = status,
            }, page, limit);

    public Task<StockReductionEntry?> GetByIdAsync(string id) => _api.GetAsync<StockReductionEntry>(Item(id));

    public Task<StockReductionEntry?> CancelAsync(string id, string reason) =>
        _api.PostAsync<StockReductionEntry>($"{Item(id)}/cancel", new CancelStockReductionRequest { Reason = reason });
}
