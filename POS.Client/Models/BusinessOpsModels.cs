using System.Text.Json.Serialization;
using POS.Client.Constants;

namespace POS.Client.Models;

// ── Other income ───────────────────────────────────────────────────
public class OtherIncomeEntry
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("warehouseId")] public PopulatedRef? Warehouse { get; set; }
    [JsonPropertyName("accountId")] public PopulatedRef? Account { get; set; }
    [JsonPropertyName("source")] public string Source { get; set; } = string.Empty;
    [JsonPropertyName("customSource")] public string CustomSource { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("date")] public DateTime? Date { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;

    public string SourceDisplay => Source == BusinessOpsEnums.IncomeSourceOther && !string.IsNullOrWhiteSpace(CustomSource)
        ? CustomSource
        : BusinessOpsEnums.IncomeSourceLabel(Source);
    public string PaymentModeLabel => BusinessOpsEnums.PaymentModeLabel(PaymentMode);
    public string LocationName => Store?.HasValue == true ? Store.Name
        : Warehouse?.HasValue == true ? Warehouse.Name : "Head Office";
    public string AccountName => Account?.HasValue == true ? Account.Name : "—";
    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
}

public class OtherIncomeStats
{
    [JsonPropertyName("total")] public decimal Total { get; set; }
}

// ── Inventory loss ─────────────────────────────────────────────────
public class InventoryLossItem
{
    [JsonPropertyName("productId")] public PopulatedRef? Product { get; set; }
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("costPrice")] public decimal CostPrice { get; set; }
    [JsonPropertyName("lineValue")] public decimal LineValue { get; set; }
    public string ProductName => Product?.Name ?? "—";
}

public class InventoryLossEntry
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("warehouseId")] public PopulatedRef? Warehouse { get; set; }
    [JsonPropertyName("lossType")] public string LossType { get; set; } = string.Empty;
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
    [JsonPropertyName("items")] public List<InventoryLossItem> Items { get; set; } = new();
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("totalValue")] public decimal TotalValue { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("date")] public DateTime? Date { get; set; }

    public string LossTypeLabel => BusinessOpsEnums.LossTypeLabel(LossType);
    public string LocationName => Store?.HasValue == true ? Store.Name
        : Warehouse?.HasValue == true ? Warehouse.Name : "—";
    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    public string ItemsSummary => Items.Count == 0 ? "—"
        : Items.Count == 1 ? $"{Items[0].ProductName} × {Items[0].Qty:0.##}"
        : $"{Items[0].ProductName} × {Items[0].Qty:0.##} (+{Items.Count - 1} more)";
}

public class InventoryLossTotals
{
    [JsonPropertyName("totalValue")] public decimal TotalValue { get; set; }
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("count")] public int Count { get; set; }
}

public class InventoryLossStats
{
    [JsonPropertyName("totals")] public InventoryLossTotals Totals { get; set; } = new();
}

// ── Stock audit ────────────────────────────────────────────────────
public class StockAuditSnapshotRow
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("unit")] public string Unit { get; set; } = string.Empty;
    [JsonPropertyName("systemQty")] public decimal SystemQty { get; set; }
    [JsonPropertyName("costPrice")] public decimal CostPrice { get; set; }
}

public class StockAuditItem
{
    [JsonPropertyName("productId")] public PopulatedRef? Product { get; set; }
    [JsonPropertyName("systemQty")] public decimal SystemQty { get; set; }
    [JsonPropertyName("countedQty")] public decimal CountedQty { get; set; }
    [JsonPropertyName("varianceQty")] public decimal VarianceQty { get; set; }
    [JsonPropertyName("costPrice")] public decimal CostPrice { get; set; }
    [JsonPropertyName("varianceValue")] public decimal VarianceValue { get; set; }
    public string ProductName => Product?.Name ?? "—";
}

public class StockAudit
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("refNo")] public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("warehouseId")] public PopulatedRef? Warehouse { get; set; }
    [JsonPropertyName("items")] public List<StockAuditItem> Items { get; set; } = new();
    [JsonPropertyName("totalSystemQty")] public decimal TotalSystemQty { get; set; }
    [JsonPropertyName("totalCountedQty")] public decimal TotalCountedQty { get; set; }
    [JsonPropertyName("totalVarianceQty")] public decimal TotalVarianceQty { get; set; }
    [JsonPropertyName("shortageValue")] public decimal ShortageValue { get; set; }
    [JsonPropertyName("excessValue")] public decimal ExcessValue { get; set; }
    [JsonPropertyName("netVarianceValue")] public decimal NetVarianceValue { get; set; }
    [JsonPropertyName("adjustmentsApplied")] public bool AdjustmentsApplied { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("date")] public DateTime? Date { get; set; }

    public string LocationName => Store?.HasValue == true ? Store.Name
        : Warehouse?.HasValue == true ? Warehouse.Name : "—";
    public string DateDisplay => Date?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    // Nothing to correct when every counted line matches the system quantity.
    public string AppliedLabel => TotalVarianceQty == 0m && ShortageValue == 0m && ExcessValue == 0m
        ? "Matched"
        : AdjustmentsApplied ? "Stock corrected" : "Count only";
}

// ── Branch requests ────────────────────────────────────────────────
public class BranchRequestItem
{
    [JsonPropertyName("productId")] public PopulatedRef? Product { get; set; }
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("approvedQty")] public decimal ApprovedQty { get; set; }
    public string ProductName => Product?.Name ?? "—";
}

public class BranchRequest
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("refNo")] public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("items")] public List<BranchRequestItem> Items { get; set; } = new();
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("priority")] public string Priority { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("notes")] public string Notes { get; set; } = string.Empty;
    [JsonPropertyName("decisionNote")] public string DecisionNote { get; set; } = string.Empty;
    [JsonPropertyName("requestedBy")] public PopulatedRef? RequestedBy { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("createdAt")] public DateTime? CreatedAt { get; set; }

    public string StoreName => Store?.Name ?? "—";
    public string RequestedByName => RequestedBy?.Name ?? "—";
    public string StatusLabel => BusinessOpsEnums.RequestStatusLabel(Status);
    public string StatusColor => BusinessOpsEnums.RequestStatusColor(Status);
    public string PriorityLabel => BusinessOpsEnums.RequestPriorityLabel(Priority);
    public bool IsUrgent => Priority == "urgent";
    public string DateDisplay => CreatedAt?.ToLocalTime().ToString("dd-MMM-yyyy") ?? "—";
    public bool IsPending => Status == BusinessOpsEnums.RequestPending;
    public bool IsApproved => Status == BusinessOpsEnums.RequestApproved;
    public string ItemsSummary => Items.Count == 0 ? "—"
        : Items.Count == 1 ? $"{Items[0].ProductName} × {Items[0].Qty:0.##}"
        : $"{Items[0].ProductName} × {Items[0].Qty:0.##} (+{Items.Count - 1} more)";
}
