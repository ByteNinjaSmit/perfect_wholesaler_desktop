using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

// Zod on the server rejects JSON null for optional fields: every optional is omitted when null.

public class SaleRefundLineRequest
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("rate")] public decimal Rate { get; set; }
    [JsonPropertyName("reasonCode")] public string ReasonCode { get; set; } = "other";
    [JsonPropertyName("disposition")] public string Disposition { get; set; } = "restock";
}

public class SaleRefundPaymentRequest
{
    [JsonPropertyName("method")] public string Method { get; set; } = "cash";
    [JsonPropertyName("accountId")] public string AccountId { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
}

public class CreateSaleRefundRequest
{
    [JsonPropertyName("scopeStoreId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ScopeStoreId { get; set; }
    [JsonPropertyName("scopeWarehouseId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ScopeWarehouseId { get; set; }
    [JsonPropertyName("customerName"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomerName { get; set; }
    [JsonPropertyName("customerMobile"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomerMobile { get; set; }
    [JsonPropertyName("notes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
    [JsonPropertyName("items")] public List<SaleRefundLineRequest> Items { get; set; } = new();
    [JsonPropertyName("payments")] public List<SaleRefundPaymentRequest> Payments { get; set; } = new();
}
