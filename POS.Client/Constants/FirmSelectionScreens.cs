namespace POS.Client.Constants;

/// <summary>Screens whose firm / scope choice is remembered per device (firm-selection.json).</summary>
public static class FirmSelectionScreens
{
    public const string SaleInvoice   = "sale-invoice";
    public const string FranchiseSale = "franchise-sale";
    public const string SaleReturn    = "sale-return";
}

/// <summary>Option keys stored in firm-selection.json: <c>store:&lt;id&gt;</c> or <c>warehouse:&lt;id&gt;</c>.</summary>
public static class FirmOptionKeys
{
    public const string StorePrefix     = "store:";
    public const string WarehousePrefix = "warehouse:";

    public static string Store(string? storeId) => StorePrefix + (storeId ?? string.Empty);
    public static string Warehouse(string? warehouseId) => WarehousePrefix + (warehouseId ?? string.Empty);
}
