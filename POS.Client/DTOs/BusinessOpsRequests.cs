using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

// Zod on the server rejects JSON null for optional fields → every optional is omitted when null.

public class CreateOtherIncomeRequest
{
    [JsonPropertyName("storeId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }
    [JsonPropertyName("warehouseId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WarehouseId { get; set; }
    [JsonPropertyName("accountId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
    [JsonPropertyName("customSource"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomSource { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = "cash";
    [JsonPropertyName("date"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Date { get; set; }
    [JsonPropertyName("notes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
}

public class InventoryLossLineRequest
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
}

public class CreateInventoryLossRequest
{
    [JsonPropertyName("storeId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }
    [JsonPropertyName("warehouseId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WarehouseId { get; set; }
    [JsonPropertyName("lossType")] public string LossType { get; set; } = string.Empty;
    [JsonPropertyName("reason"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; set; }
    [JsonPropertyName("date"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Date { get; set; }
    [JsonPropertyName("items")] public List<InventoryLossLineRequest> Items { get; set; } = new();
}

public class StockAuditLineRequest
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("countedQty")] public decimal CountedQty { get; set; }
}

public class CreateStockAuditRequest
{
    [JsonPropertyName("storeId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }
    [JsonPropertyName("warehouseId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WarehouseId { get; set; }
    [JsonPropertyName("applyAdjustments")] public bool ApplyAdjustments { get; set; } = true;
    [JsonPropertyName("notes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
    [JsonPropertyName("items")] public List<StockAuditLineRequest> Items { get; set; } = new();
}

public class BranchRequestLineRequest
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
}

public class CreateBranchRequestRequest
{
    [JsonPropertyName("storeId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }
    [JsonPropertyName("priority")] public string Priority { get; set; } = "normal";
    [JsonPropertyName("notes"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; set; }
    [JsonPropertyName("items")] public List<BranchRequestLineRequest> Items { get; set; } = new();
}

public class ApproveBranchRequestLine
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("approvedQty")] public decimal ApprovedQty { get; set; }
}

public class ApproveBranchRequestRequest
{
    [JsonPropertyName("decisionNote"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DecisionNote { get; set; }
    [JsonPropertyName("items"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ApproveBranchRequestLine>? Items { get; set; }
}

public class DecisionNoteRequest
{
    [JsonPropertyName("decisionNote"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DecisionNote { get; set; }
}

public class FulfilBranchRequestRequest
{
    [JsonPropertyName("transferId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TransferId { get; set; }
    [JsonPropertyName("decisionNote"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DecisionNote { get; set; }
}
