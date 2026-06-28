using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

// ─────────────────────────────────────────────────────────────────────────────
// Write DTOs for the Dead Stock Inventory module. Optional props are dropped on
// serialize (WhenWritingNull) because the server's zod schemas reject `null` for
// optional fields — blanks must arrive as `undefined`.
// ─────────────────────────────────────────────────────────────────────────────

// POST /dead-stock-inventory
public class CreateDeadStockRequest
{
    [JsonPropertyName("locationType")] public string LocationType { get; set; } = "store";

    [JsonPropertyName("warehouseId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WarehouseId { get; set; }

    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }

    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("quantity")] public decimal Quantity { get; set; }

    [JsonPropertyName("costPrice")] public decimal CostPrice { get; set; }
    [JsonPropertyName("reason")] public string Reason { get; set; } = "damaged";
    [JsonPropertyName("condition")] public string Condition { get; set; } = "damaged";
    [JsonPropertyName("deductFromInventory")] public bool DeductFromInventory { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

// PATCH /dead-stock-inventory/:id/status
public class UpdateDeadStockStatusRequest
{
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

// PATCH /dead-stock-inventory/:id/quantity
public class AdjustDeadStockQtyRequest
{
    [JsonPropertyName("quantity")] public decimal Quantity { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}

// PATCH /dead-stock-inventory/:id/move
public class MoveDeadStockRequest
{
    [JsonPropertyName("targetLocationType")] public string TargetLocationType { get; set; } = "store";

    [JsonPropertyName("targetWarehouseId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TargetWarehouseId { get; set; }

    [JsonPropertyName("targetStoreId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TargetStoreId { get; set; }

    [JsonPropertyName("quantity")] public decimal Quantity { get; set; }

    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
}
