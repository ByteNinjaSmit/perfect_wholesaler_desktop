using System.Text.Json.Serialization;

namespace POS.Client.Models;

public class StoreProductLookup
{
    [JsonPropertyName("product")]
    public StoreProductInfo? Product { get; set; }

    [JsonPropertyName("availableQty")]
    public decimal AvailableQty { get; set; }

    [JsonPropertyName("pricing")]
    public StoreProductPricing? Pricing { get; set; }
}

public class StoreProductInfo
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }
}

public class StoreProductPricing
{
    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }
}
