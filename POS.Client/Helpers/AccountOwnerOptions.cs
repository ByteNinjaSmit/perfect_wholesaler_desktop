using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Helpers;

/// <summary>Builds the head office owner list: central, the warehouse, then each store.</summary>
public static class AccountOwnerOptions
{
    public static List<AccountOwnerOption> Build(Warehouse? warehouse, IEnumerable<Store> stores)
    {
        var options = new List<AccountOwnerOption> { AccountOwnerOption.Central };
        if (!string.IsNullOrEmpty(warehouse?.Id))
            options.Add(AccountOwnerOption.ForWarehouse(warehouse.Id, warehouse.Name));
        options.AddRange(stores.Select(s => AccountOwnerOption.ForStore(s.Id, s.Name)));
        return options;
    }

    /// <summary>A list that could not be loaded leaves only its own entries out; the error is reported.</summary>
    public static async Task<List<AccountOwnerOption>> LoadAsync(
        IStoreService stores, IWarehouseService warehouses, Action<string>? onError = null)
    {
        Warehouse? warehouse = null;
        IEnumerable<Store> storeList = Array.Empty<Store>();
        try { warehouse = await warehouses.GetAsync(); }
        catch (Exception ex) { onError?.Invoke($"Failed to load the warehouse: {ex.Message}"); }
        try { storeList = await stores.GetAllAsync(); }
        catch (Exception ex) { onError?.Invoke($"Failed to load stores: {ex.Message}"); }
        return Build(warehouse, storeList);
    }

    /// <summary>
    /// The entry of <paramref name="owner"/>. An owner missing from the list (not loaded, inactive) is
    /// added, so saving an account never moves it by accident.
    /// </summary>
    public static AccountOwnerOption Select(List<AccountOwnerOption> options, AccountOwnerOption? owner)
    {
        if (owner?.Kind == null) return options[0];
        var match = options.FirstOrDefault(o => o.Matches(owner));
        if (match != null) return match;
        options.Add(owner);
        return owner;
    }
}
