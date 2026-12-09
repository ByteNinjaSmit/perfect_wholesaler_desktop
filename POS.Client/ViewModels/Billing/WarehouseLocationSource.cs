using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Billing;

/// <summary>
/// Warehouse Selling location: the single business warehouse, locked. Stock is searched in the
/// warehouse inventory (same calls as Franchise Sale) and mapped to the billing lookup shape.
/// Warehouse bills are company-level, so the store scope is always null.
/// </summary>
public sealed class WarehouseLocationSource : IBillingLocationSource
{
    private readonly IWarehouseSalesService _api;
    private readonly IProductService _products;
    private readonly IInventoryService _inventory;

    public WarehouseLocationSource(IWarehouseSalesService api, IProductService products, IInventoryService inventory)
    {
        _api = api;
        _products = products;
        _inventory = inventory;
    }

    public async Task<BillingLocations> LoadAsync()
    {
        var ctx = await _api.GetContextAsync();
        var wh = ctx?.Warehouse;
        if (wh == null || string.IsNullOrEmpty(wh.Id))
            return new BillingLocations(Array.Empty<Store>(), null, Editable: false, FirmMemoryEnabled: false, null);

        var store = new Store { Id = wh.Id, Name = wh.Name, IsActive = true };
        return new BillingLocations(new[] { store }, store, Editable: false, FirmMemoryEnabled: false, null);
    }

    public async Task<StoreProductLookup?> FindByBarcodeAsync(string locationId, string code, CancellationToken ct = default)
    {
        var item = await ProductScanResolver.FindWarehouseItemByBarcodeAsync(_products, _inventory, code, ct);
        return InventoryLookupMapper.ToLookup(item);
    }

    public async Task<List<StoreProductLookup>> SearchAsync(string locationId, string query, int limit, CancellationToken ct = default)
    {
        var page = await _inventory.GetInventoryAsync(warehouse: true, search: query, page: 1, limit: limit, ct: ct);
        return InventoryLookupMapper.ToLookups(page.Items);
    }

    public string? ScopeStoreId(string? locationId) => null;
}
