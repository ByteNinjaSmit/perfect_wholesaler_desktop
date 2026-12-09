namespace POS.Client.Constants;

/// <summary>
/// Identifiers and fixed texts of the Sale Invoice billing modes. One screen (SalesView) serves
/// both: the store "Sale Invoice" (retail) and the head-office "Warehouse Selling" (wholesale).
/// </summary>
public static class SaleBillingModes
{
    public const string Retail    = "retail";
    public const string Warehouse = "warehouse";

    // Navigation keys (MainWindow ViewModuleMap / NavigationService).
    public const string RetailNavKey    = "Sales";
    public const string WarehouseNavKey = "WarehouseSale";
    /// <summary>Navigation key of the Warehouse Sale List report (Reports menu; same module gate, central users only).</summary>
    public const string WarehouseReportNavKey = "WarehouseSaleReport";

    public const string RetailTitle    = "Sale Invoice";
    public const string WarehouseTitle = "Warehouse Selling";

    /// <summary>Badge shown next to the title so the operator never mistakes the mode.</summary>
    public const string WarehouseModeBadge = "WHOLESALE RATE";

    // Bill-number fallback prefixes when the server cannot be reached.
    public const string RetailBillNoPrefix    = "SALE";
    public const string WarehouseBillNoPrefix = "WHS";

    // Status / validation texts that differ per mode.
    public const string RetailNoLocationMessage    = "Select a store first.";
    public const string WarehouseNoLocationMessage = "The warehouse could not be loaded. Press Refresh to try again.";
    public const string RetailProductNotFound      = "Product not found in this store's inventory.";
    public const string WarehouseProductNotFound   = "Product not found in the warehouse stock.";
    public const string WholesaleRateMissing       = "Wholesale rate not set for this product – enter a rate.";
    public const string RetailOutOfStock           = "{0} is out of stock in this store.";
    public const string WarehouseOutOfStock        = "{0} is out of stock in the warehouse.";

    // Mark appended to a required field's label.
    public const string RequiredMark = " *";

    // Store-list / location constants.
    public const int SearchResultLimit = 10;
    public const int TodayListLimit    = 200;
}
