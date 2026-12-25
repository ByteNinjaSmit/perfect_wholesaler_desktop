using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

// The server's validation rejects JSON null, so every member here is non-null.

public class StockAvailabilityRequest
{
    [JsonPropertyName("locationType")] public string LocationType { get; set; } = string.Empty;
    [JsonPropertyName("locationId")] public string LocationId { get; set; } = string.Empty;
    [JsonPropertyName("productIds")] public List<string> ProductIds { get; set; } = new();
}

public class CreateStockReductionRequest
{
    [JsonPropertyName("clientRequestId")] public string ClientRequestId { get; set; } = string.Empty;
    [JsonPropertyName("locationType")] public string LocationType { get; set; } = string.Empty;
    [JsonPropertyName("locationId")] public string LocationId { get; set; } = string.Empty;
    [JsonPropertyName("asOfDate")] public string AsOfDate { get; set; } = string.Empty;
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("items")] public List<StockReductionLineRequest> Items { get; set; } = new();
}

public class StockReductionLineRequest
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
}

public class CancelStockReductionRequest
{
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
}
