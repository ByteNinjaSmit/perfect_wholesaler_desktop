using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Represents one active inventory batch returned by
/// GET /inventory/product-batches?productId=&storeId=
/// Works for both WarehouseBatch (wholesale) and StoreBatch (store sale).
/// </summary>
public class InventoryBatch
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("purchaseId")]
    public string? PurchaseId { get; set; }

    [JsonPropertyName("transferId")]
    public string? TransferId { get; set; }

    [JsonPropertyName("supplierId")]
    public SupplierRef? SupplierId { get; set; }

    [JsonPropertyName("batchNumber")]
    public string? BatchNumber { get; set; }

    [JsonPropertyName("remainingQty")]
    public decimal RemainingQty { get; set; }

    [JsonPropertyName("purchaseRate")]
    public decimal PurchaseRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("batchDate")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime BatchDate { get; set; }

    // Display helpers (not from API)
    public string SupplierName => SupplierId?.Name ?? "—";
    public string BatchDateDisplay => BatchDate.ToString("dd-MMM-yy");
}

public class SupplierRef
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}
