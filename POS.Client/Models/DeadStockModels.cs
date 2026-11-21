using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using POS.Client.Constants;

namespace POS.Client.Models;

// One row of GET /dead-stock-inventory (paginated). Product fields are denormalised
// on the entry, so the grid binds scalars directly — no populate fallback needed.
// NamedRef / UserRef are reused from Transfer.cs (same namespace).
public class DeadStockEntry
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("locationType")]
    public string LocationType { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    public NamedRef? Store { get; set; }

    [JsonPropertyName("warehouseId")]
    public NamedRef? Warehouse { get; set; }

    [JsonPropertyName("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = "pcs";

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("costPrice")]
    public decimal CostPrice { get; set; }

    [JsonPropertyName("stockValue")]
    public decimal StockValue { get; set; }

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;

    [JsonPropertyName("condition")]
    public string Condition { get; set; } = string.Empty;

    [JsonPropertyName("sourceType")]
    public string SourceType { get; set; } = string.Empty;

    [JsonPropertyName("sourceLabel")]
    public string SourceLabel { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("entryDate")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? EntryDate { get; set; }

    [JsonPropertyName("inventoryAdjusted")]
    public bool InventoryAdjusted { get; set; }

    // ── Binding-friendly projections ──
    public string LocationName =>
        LocationType == DeadStockEnums.LocationStore ? (Store?.Name ?? "Store") : (Warehouse?.Name ?? "Warehouse");
    public string ReasonLabel => DeadStockEnums.ReasonLabel(Reason);
    public string ConditionLabel => DeadStockEnums.ConditionLabel(Condition);
    public string StatusLabel => DeadStockEnums.StatusLabel(Status);
    public string SourceTypeLabel => DeadStockEnums.SourceTypeLabel(SourceType);
    public string StatusColor => DeadStockEnums.StatusColor(Status);
    public string EntryDateDisplay => EntryDate?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";

    // Action gates — only in-stock entries can transition / move / adjust.
    public bool IsInStock => Status == DeadStockEnums.StatusInStock;
}

// One audit-trail line on GET /dead-stock-inventory/:id.
public class DeadStockHistoryItem
{
    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("fromStatus")]
    public string? FromStatus { get; set; }

    [JsonPropertyName("toStatus")]
    public string? ToStatus { get; set; }

    [JsonPropertyName("note")]
    public string Note { get; set; } = string.Empty;

    [JsonPropertyName("performedBy")]
    public UserRef? PerformedBy { get; set; }

    [JsonPropertyName("at")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? At { get; set; }

    public string PerformedByName => PerformedBy?.Display ?? "—";
    public string AtDisplay => At?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? "—";
    public string FromTo => string.IsNullOrEmpty(FromStatus) && string.IsNullOrEmpty(ToStatus)
        ? "—"
        : $"{(string.IsNullOrEmpty(FromStatus) ? "—" : DeadStockEnums.StatusLabel(FromStatus!))} → {(string.IsNullOrEmpty(ToStatus) ? "—" : DeadStockEnums.StatusLabel(ToStatus!))}";
    public string ActionLabel => Action.Length == 0
        ? "—"
        : char.ToUpper(Action[0]) + Action[1..].Replace('_', ' ');
}

// Full document from GET /dead-stock-inventory/:id (read-only detail).
public class DeadStockDetail : DeadStockEntry
{
    [JsonPropertyName("createdBy")]
    public UserRef? CreatedBy { get; set; }

    [JsonPropertyName("createdAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? CreatedAt { get; set; }

    [JsonPropertyName("history")]
    public List<DeadStockHistoryItem> History { get; set; } = new();

    public string CreatedByName => CreatedBy?.Display ?? "—";
    public string CreatedDisplay => CreatedAt?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? "—";
}

// GET /dead-stock-inventory/overview.
public class DeadStockOverview
{
    [JsonPropertyName("totalEntries")]
    public int TotalEntries { get; set; }

    [JsonPropertyName("totalQuantity")]
    public decimal TotalQuantity { get; set; }

    [JsonPropertyName("totalValue")]
    public decimal TotalValue { get; set; }

    [JsonPropertyName("inStockEntries")]
    public int InStockEntries { get; set; }

    [JsonPropertyName("inStockValue")]
    public decimal InStockValue { get; set; }
}
