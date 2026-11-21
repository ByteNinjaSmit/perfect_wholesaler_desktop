using System.Text.Json.Serialization;

namespace POS.Client.Models;

// One row of the unified, role-aware inventory list returned by GET /inventory.
// Backend shape (warehouse or store scope, same envelope):
//   { _id, productId: {…}, quantity, reservedQty, availableQty, updatedAt, pricing }
public class InventoryItem
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("productId")]
    public InventoryProduct? Product { get; set; }

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("reservedQty")]
    public decimal ReservedQty { get; set; }

    [JsonPropertyName("availableQty")]
    public decimal AvailableQty { get; set; }

    [JsonPropertyName("updatedAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? UpdatedAt { get; set; }

    [JsonPropertyName("pricing")]
    public InventoryPricing? Pricing { get; set; }

    // ── Binding-friendly projections (no logic duplicated in the view) ──
    public string ProductName => Product?.Name ?? string.Empty;
    public string Barcode     => Product?.Barcode ?? string.Empty;
    public string Unit        => Product?.Unit ?? string.Empty;
    public decimal Mrp           => Pricing?.Mrp ?? 0m;
    public decimal RetailRate    => Pricing?.RetailRate ?? 0m;
    public decimal WholesaleRate => Pricing?.WholesaleRate ?? 0m;
    public decimal PurchaseRate  => Pricing?.PurchaseRate ?? 0m;

    // Stock valuations on the available (unreserved) quantity.
    public decimal PurchaseValue => AvailableQty * PurchaseRate;
    public decimal SaleValue     => AvailableQty * RetailRate;

    public bool IsOutOfStock => AvailableQty <= 0;
    public bool IsLowStock   => AvailableQty > 0 && AvailableQty <= LowStockThreshold;

    // Mirrors backend 'low' filter (availableQty in (0, 10])
    public const int LowStockThreshold = 10;
}

/// <summary>
/// Valuation totals over the entire stock at a location (GET /inventory/summary).
/// Values every row on its available (unreserved) qty, matching the grid columns.
/// </summary>
public class InventoryValuation
{
    [JsonPropertyName("totalItems")] public int TotalItems { get; set; }
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("availableQty")] public decimal AvailableQty { get; set; }
    [JsonPropertyName("purchaseValue")] public decimal PurchaseValue { get; set; }
    [JsonPropertyName("saleValue")] public decimal SaleValue { get; set; }
}

public class InventoryProduct
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("shortCode")]
    public string ShortCode { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }
}

public class InventoryPricing
{
    [JsonPropertyName("purchaseRate")]
    public decimal PurchaseRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }
}
