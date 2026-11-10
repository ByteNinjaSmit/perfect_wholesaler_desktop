using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

/// <summary>A place that holds stock: the central warehouse or one store.</summary>
public sealed class StockLocation
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsWarehouse { get; init; }
    public string Display => IsWarehouse ? $"🏭 {Name}" : $"🏬 {Name}";
    public override string ToString() => Display;

    /// <summary>storeId for the API (null for the warehouse).</summary>
    public string? StoreId => IsWarehouse ? null : Id;
    /// <summary>warehouseId for the API (null for a store).</summary>
    public string? WarehouseId => IsWarehouse ? Id : null;
}

public interface IStockLocationProvider
{
    /// <summary>
    /// Locations the signed-in user may operate on: store users get only their own store,
    /// super admin gets the warehouse plus every store.
    /// </summary>
    Task<List<StockLocation>> GetForCurrentUserAsync();
}

public sealed class StockLocationProvider : IStockLocationProvider
{
    private readonly IAuthService _auth;
    private readonly IStoreService _stores;
    private readonly IWarehouseService _warehouses;

    public StockLocationProvider(IAuthService auth, IStoreService stores, IWarehouseService warehouses)
    {
        _auth = auth;
        _stores = stores;
        _warehouses = warehouses;
    }

    public async Task<List<StockLocation>> GetForCurrentUserAsync()
    {
        var user = _auth.CurrentUser;
        var result = new List<StockLocation>();

        if (!string.IsNullOrEmpty(user?.StoreId))
        {
            result.Add(new StockLocation
            {
                Id = user!.StoreId!,
                Name = string.IsNullOrWhiteSpace(user.StoreName) ? "My Store" : user.StoreName!,
            });
            return result;
        }

        var warehouse = await _warehouses.GetAsync();
        if (warehouse != null && !string.IsNullOrEmpty(warehouse.Id))
            result.Add(new StockLocation { Id = warehouse.Id, Name = warehouse.Name, IsWarehouse = true });

        foreach (var s in await _stores.GetAllAsync())
            result.Add(new StockLocation { Id = s.Id, Name = s.Name });

        return result;
    }
}
