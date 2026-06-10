using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

public class CreatePurchaseRequest
{
    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("referenceNumber")]
    public string? ReferenceNumber { get; set; }

    [JsonPropertyName("billDate")]
    public string? BillDate { get; set; }

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; } = "credit";

    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }

    [JsonPropertyName("source")]
    public string Source { get; set; } = "external";

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("items")]
    public List<CreatePurchaseItemRequest> Items { get; set; } = new();
}

public class CreatePurchaseItemRequest
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("rateWithoutGST")]
    public decimal RateWithoutGST { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }
}
