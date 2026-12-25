using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Inventory / Stock report payloads returned by /reports/inventory/*.
/// Quantity = physical unit movement over the range + point-in-time current stock.
/// Value    = every figure valued with the scope's inventory cost (warehouse FIFO cost,
///            company-store transfer cost, franchise wholesale cost). Money is net of GST.
/// </summary>
public class InventoryQtyStats
{
    [JsonPropertyName("totalProducts")] public decimal TotalProducts { get; set; }
    [JsonPropertyName("totalVariants")] public decimal TotalVariants { get; set; }
    [JsonPropertyName("currentStockQty")] public decimal CurrentStockQty { get; set; }
    [JsonPropertyName("openingStockQty")] public decimal OpeningStockQty { get; set; }
    [JsonPropertyName("stockReductionQty")] public decimal StockReductionQty { get; set; }
    [JsonPropertyName("purchasedQty")] public decimal PurchasedQty { get; set; }
    [JsonPropertyName("soldQty")] public decimal SoldQty { get; set; }
    [JsonPropertyName("transferInQty")] public decimal TransferInQty { get; set; }
    [JsonPropertyName("transferOutQty")] public decimal TransferOutQty { get; set; }
    [JsonPropertyName("franchiseSaleQty")] public decimal FranchiseSaleQty { get; set; }
    [JsonPropertyName("purchaseReturnQty")] public decimal PurchaseReturnQty { get; set; }
    [JsonPropertyName("salesReturnQty")] public decimal SalesReturnQty { get; set; }
    [JsonPropertyName("damagedQty")] public decimal DamagedQty { get; set; }
    [JsonPropertyName("adjustedQty")] public decimal AdjustedQty { get; set; }
    [JsonPropertyName("availableQty")] public decimal AvailableQty { get; set; }
}

public class InventoryValueStats
{
    [JsonPropertyName("currentInventoryValue")] public decimal CurrentInventoryValue { get; set; }
    [JsonPropertyName("openingStockValue")] public decimal OpeningStockValue { get; set; }
    [JsonPropertyName("stockReductionValue")] public decimal StockReductionValue { get; set; }
    [JsonPropertyName("purchaseValue")] public decimal PurchaseValue { get; set; }
    [JsonPropertyName("salesValue")] public decimal SalesValue { get; set; }
    [JsonPropertyName("transferInValue")] public decimal TransferInValue { get; set; }
    [JsonPropertyName("transferOutValue")] public decimal TransferOutValue { get; set; }
    [JsonPropertyName("franchiseSaleValue")] public decimal FranchiseSaleValue { get; set; }
    [JsonPropertyName("purchaseReturnValue")] public decimal PurchaseReturnValue { get; set; }
    [JsonPropertyName("salesReturnValue")] public decimal SalesReturnValue { get; set; }
    [JsonPropertyName("damagedValue")] public decimal DamagedValue { get; set; }
    [JsonPropertyName("adjustmentValue")] public decimal AdjustmentValue { get; set; }
}

/// <summary>One entity block (Warehouse or a single Store) for the scope card strip.</summary>
public class InventoryScopeCard
{
    [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("currentStockQty")] public decimal CurrentStockQty { get; set; }
    [JsonPropertyName("currentInventoryValue")] public decimal CurrentInventoryValue { get; set; }
    [JsonPropertyName("availableQty")] public decimal AvailableQty { get; set; }
}

public class InventoryRange
{
    [JsonPropertyName("from")] public string? From { get; set; }
    [JsonPropertyName("to")] public string? To { get; set; }
}

/// <summary>Whole-scope inventory summary (header statistics + per-entity cards).</summary>
public class InventorySummary
{
    [JsonPropertyName("range")] public InventoryRange? Range { get; set; }
    [JsonPropertyName("scope")] public string Scope { get; set; } = string.Empty;
    [JsonPropertyName("quantity")] public InventoryQtyStats Quantity { get; set; } = new();
    [JsonPropertyName("value")] public InventoryValueStats Value { get; set; } = new();
    [JsonPropertyName("cards")] public List<InventoryScopeCard> Cards { get; set; } = new();
}

/// <summary>One row of the per-product inventory drilldown.</summary>
public class InventoryProductRow
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("unit")] public string Unit { get; set; } = string.Empty;
    [JsonPropertyName("currentStockQty")] public decimal CurrentStockQty { get; set; }
    [JsonPropertyName("availableQty")] public decimal AvailableQty { get; set; }
    [JsonPropertyName("inventoryCost")] public decimal InventoryCost { get; set; }
    [JsonPropertyName("currentValue")] public decimal CurrentValue { get; set; }
    [JsonPropertyName("openingStockQty")] public decimal OpeningStockQty { get; set; }
    [JsonPropertyName("stockReductionQty")] public decimal StockReductionQty { get; set; }
    [JsonPropertyName("purchasedQty")] public decimal PurchasedQty { get; set; }
    [JsonPropertyName("soldQty")] public decimal SoldQty { get; set; }
    [JsonPropertyName("salesReturnQty")] public decimal SalesReturnQty { get; set; }
    [JsonPropertyName("purchaseReturnQty")] public decimal PurchaseReturnQty { get; set; }
    [JsonPropertyName("transferInQty")] public decimal TransferInQty { get; set; }
    [JsonPropertyName("transferOutQty")] public decimal TransferOutQty { get; set; }
    [JsonPropertyName("franchiseSaleQty")] public decimal FranchiseSaleQty { get; set; }
    [JsonPropertyName("stockStatus")] public string StockStatus { get; set; } = string.Empty;
}

/// <summary>Flattened label/value tile for the statistics header (built in the view model).</summary>
public class InventoryStatTile
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    /// <summary>True → currency figure (₹ prefix already applied by the view model).</summary>
    public bool IsValue { get; set; }
    /// <summary>Muted styling for the always-present current-stock anchor tiles.</summary>
    public bool IsPrimary { get; set; }
}
