using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>One posted opening stock entry (/opening-stock).</summary>
public class OpeningStockEntry
{
    private const string DayFormat = "dd-MMM-yyyy";
    private const string Missing = "—";

    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;

    [JsonPropertyName("refNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RefNo { get; set; } = string.Empty;

    [JsonPropertyName("locationType")] public string LocationType { get; set; } = string.Empty;
    [JsonPropertyName("warehouseId")] public PopulatedRef? Warehouse { get; set; }
    [JsonPropertyName("storeId")] public PopulatedRef? Store { get; set; }
    [JsonPropertyName("asOfDate")] public DateTime? AsOfDate { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }
    [JsonPropertyName("items")] public List<OpeningStockEntryItem> Items { get; set; } = new();
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("totalValue")] public decimal TotalValue { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;

    [JsonPropertyName("createdBy")]
    [JsonConverter(typeof(UserRefConverter))]
    public UserRef? CreatedBy { get; set; }

    [JsonPropertyName("createdAt")] public DateTime? CreatedAt { get; set; }

    [JsonPropertyName("cancelledBy")]
    [JsonConverter(typeof(UserRefConverter))]
    public UserRef? CancelledBy { get; set; }

    [JsonPropertyName("cancelledAt")] public DateTime? CancelledAt { get; set; }
    [JsonPropertyName("cancelReason")] public string? CancelReason { get; set; }

    /// <summary>Detail reply only: false once any of the entry's stock has moved (the server refuses the cancel too).</summary>
    [JsonPropertyName("canCancel")] public bool? CanCancel { get; set; }

    [JsonIgnore] public bool IsCancellable => !IsCancelled && CanCancel != false;

    /// <summary>Not cancelled, but its stock moved: corrections go through Stock Reduction.</summary>
    [JsonIgnore] public bool IsLockedByMovement => !IsCancelled && CanCancel == false;

    /// <summary>Filled by the list screen when the API sends a bare location id.</summary>
    [JsonIgnore] public string? ResolvedLocationName { get; set; }

    [JsonIgnore]
    private bool IsStoreLocation => LocationType == OpeningStockConstants.LocationStore;

    [JsonIgnore]
    public string LocationId => (IsStoreLocation ? Store?.Id : Warehouse?.Id) ?? string.Empty;

    [JsonIgnore]
    public string LocationName
    {
        get
        {
            var populated = IsStoreLocation ? Store?.Name : Warehouse?.Name;
            if (!string.IsNullOrWhiteSpace(populated)) return populated;
            if (!string.IsNullOrWhiteSpace(ResolvedLocationName)) return ResolvedLocationName;
            return IsStoreLocation ? "Store" : "Warehouse";
        }
    }

    [JsonIgnore] public string AsOfDisplay => AsOfDate is { } d ? IstDateTime.Format(d, DayFormat) : Missing;
    [JsonIgnore] public string StatusLabel => OpeningStockConstants.StatusLabel(Status);
    [JsonIgnore] public bool IsCancelled => Status == OpeningStockConstants.StatusCancelled;

    /// <summary>Header lines of the detail pane.</summary>
    [JsonIgnore]
    public string Description
    {
        get
        {
            var text = $"Ref {RefNo} · {LocationName} · as of {AsOfDisplay} · {StatusLabel}\nReason: {Reason}";
            if (!string.IsNullOrWhiteSpace(CreatedBy?.Display)) text += $"\nEntered by {CreatedBy.Display}";
            if (!string.IsNullOrWhiteSpace(CancelReason)) text += $"\nCancel reason: {CancelReason}";
            if (IsLockedByMovement) text += "\nStock of this entry has already moved, so it cannot be cancelled. Use Stock Reduction to correct it.";
            return text;
        }
    }
}

public class OpeningStockEntryItem
{
    [JsonPropertyName("productId")] public PopulatedRef? Product { get; set; }
    [JsonPropertyName("productName")] public string ProductName { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string? Barcode { get; set; }
    [JsonPropertyName("unit")] public string? Unit { get; set; }
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("purchaseRate")] public decimal PurchaseRate { get; set; }
    [JsonPropertyName("mrp")] public decimal Mrp { get; set; }
    [JsonPropertyName("retailRate")] public decimal RetailRate { get; set; }
    [JsonPropertyName("wholesaleRate")] public decimal WholesaleRate { get; set; }

    [JsonPropertyName("batchNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? BatchNo { get; set; }

    [JsonPropertyName("reversedQty")] public decimal ReversedQty { get; set; }

    [JsonIgnore] public decimal Value => Qty * PurchaseRate;
}

/// <summary>Reply of POST /opening-stock/preview.</summary>
public class OpeningStockPreview
{
    [JsonPropertyName("warnings")] public List<OpeningStockWarning> Warnings { get; set; } = new();
}

public class OpeningStockWarning
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
}
