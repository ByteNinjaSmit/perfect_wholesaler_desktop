using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public sealed class OpeningStockService : IOpeningStockService
{
    private const string Path = "opening-stock";
    private readonly OpsApiClient _api;

    public OpeningStockService(OpsApiClient api) => _api = api;

    private static string Item(string id) => $"{Path}/{Uri.EscapeDataString(id)}";

    public async Task<OpeningStockPreview> PreviewAsync(OpeningStockPreviewRequest request) =>
        await _api.PostAsync<OpeningStockPreview>($"{Path}/preview", request) ?? new OpeningStockPreview();

    public Task<OpeningStockEntry?> CreateAsync(CreateOpeningStockRequest request) =>
        _api.PostAsync<OpeningStockEntry>(Path, request);

    public Task<PagedResponse<OpeningStockEntry>> ListAsync(
        string? locationType, string? locationId, string? status, int page, int limit) =>
        _api.GetPagedAsync<OpeningStockEntry>(Path,
            new Dictionary<string, object?>
            {
                ["locationType"] = locationType,
                ["locationId"] = locationId,
                ["status"] = status,
            }, page, limit);

    public Task<OpeningStockEntry?> GetByIdAsync(string id) => _api.GetAsync<OpeningStockEntry>(Item(id));

    public Task<OpeningStockEntry?> CancelAsync(string id, string reason) =>
        _api.PostAsync<OpeningStockEntry>($"{Item(id)}/cancel", new CancelOpeningStockRequest { Reason = reason });
}
