namespace POS.Client.Models;

// A selectable scope in the inventory header dropdown (super admin only).
// Warehouse (central) => IsWarehouse=true, StoreId=null.
// A specific store    => IsWarehouse=false, StoreId set.
public class InventoryLocationOption
{
    public string Name { get; set; } = string.Empty;
    public string? StoreId { get; set; }
    public bool IsWarehouse { get; set; }

    public static InventoryLocationOption Warehouse(string label = "Warehouse (Central)")
        => new() { Name = label, IsWarehouse = true, StoreId = null };

    public static InventoryLocationOption ForStore(Store store)
        => new() { Name = store.Name, IsWarehouse = false, StoreId = store.Id };
}
