namespace POS.Client.Constants;

/// <summary>Values of GET /inventory/product-history and their user-facing texts.</summary>
public static class ProductHistoryConstants
{
    public const int PageSize = 20;

    public const string KindPrice = "price";

    public const string ActionPricePropagated = "PRICE_PROPAGATED_FROM_PURCHASE";

    private const string SourceOpeningStock = "opening_stock";
    private const string SourceExchange = "sale_return_exchange";

    public const string AddedColor = "#1B7A33";
    public const string ReducedColor = "#C62828";
    public const string PriceColor = "#1565C0";
    public const string NeutralColor = "#757575";

    /// <summary>What happened, for a stock movement.</summary>
    public static string StockTitle(string action, string referenceType, decimal qtyChange) => action switch
    {
        "opening_stock"   => qtyChange < 0 ? "Opening stock cancelled" : "Opening stock added",
        "stock_reduction" => qtyChange > 0 ? "Stock reduction cancelled" : "Stock reduced",
        "purchase"        => "Purchase added",
        "sale"            => referenceType == SourceExchange ? "Given in exchange" : "Sold",
        "sale_return"     => "Sale return / cancelled sale",
        "purchase_return" => "Purchase return / cancelled purchase",
        "transfer_in"     => "Transfer received",
        "transfer_out"    => "Transfer sent",
        "reserve"         => "Reserved",
        "release_reserve" => "Reservation released",
        _ => referenceType switch
        {
            "inventory_loss"       => "Inventory loss",
            "stock_audit"          => "Stock audit correction",
            "dead_stock_inventory" => qtyChange < 0 ? "Moved to dead stock" : "Back from dead stock",
            _                      => "Stock adjusted",
        },
    };

    /// <summary>What happened, for a price row.</summary>
    public static string PriceTitle(string action, string referenceType, bool created) =>
        created ? "Product created"
        : action == ActionPricePropagated ? "Price changed by purchase"
        : referenceType == SourceOpeningStock ? "Price set by opening stock"
        : "Price changed";

    /// <summary>A reservation holds stock back but does not change the quantity.</summary>
    public static bool IsReservation(string action) => action is "reserve" or "release_reserve";

    public static string RateLabel(string field) => field switch
    {
        "purchaseRate"  => "Cost",
        "mrp"           => "MRP",
        "retailRate"    => "Retail",
        "wholesaleRate" => "Wholesale",
        _               => field,
    };
}
