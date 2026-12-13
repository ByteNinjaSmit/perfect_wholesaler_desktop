using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

// The server's validation rejects JSON null, so every member here is non-null.

public class OpeningStockPreviewRequest
{
    [JsonPropertyName("locationType")] public string LocationType { get; set; } = string.Empty;
    [JsonPropertyName("locationId")] public string LocationId { get; set; } = string.Empty;
    [JsonPropertyName("productIds")] public List<string> ProductIds { get; set; } = new();
}

public class CreateOpeningStockRequest
{
    [JsonPropertyName("clientRequestId")] public string ClientRequestId { get; set; } = string.Empty;
    [JsonPropertyName("locationType")] public string LocationType { get; set; } = string.Empty;
    [JsonPropertyName("locationId")] public string LocationId { get; set; } = string.Empty;
    [JsonPropertyName("asOfDate")] public string AsOfDate { get; set; } = string.Empty;
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("items")] public List<OpeningStockLineRequest> Items { get; set; } = new();
}

public class OpeningStockLineRequest
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("purchaseRate")] public decimal PurchaseRate { get; set; }
    [JsonPropertyName("mrp")] public decimal Mrp { get; set; }
    [JsonPropertyName("retailRate")] public decimal RetailRate { get; set; }
    [JsonPropertyName("wholesaleRate")] public decimal WholesaleRate { get; set; }
}

public class CancelOpeningStockRequest
{
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
}
