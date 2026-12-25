using System.Text.Json.Serialization;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>One posted stock reduction entry (/stock-reductions).</summary>
public class StockReductionEntry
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
    [JsonPropertyName("items")] public List<StockReductionEntryItem> Items { get; set; } = new();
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
    [JsonIgnore] public string StatusLabel => StockReductionConstants.StatusLabel(Status);
    [JsonIgnore] public bool IsCancelled => Status == StockReductionConstants.StatusCancelled;

    /// <summary>Header lines of the detail pane.</summary>
    [JsonIgnore]
    public string Description
    {
        get
        {
            var text = $"Ref {RefNo} · {LocationName} · on {AsOfDisplay} · {StatusLabel}\nReason: {Reason}";
            if (!string.IsNullOrWhiteSpace(CreatedBy?.Display)) text += $"\nEntered by {CreatedBy.Display}";
            if (!string.IsNullOrWhiteSpace(CancelReason)) text += $"\nCancel reason: {CancelReason}";
            return text;
        }
    }
}

public class StockReductionEntryItem
{
    [JsonPropertyName("productId")] public PopulatedRef? Product { get; set; }
    [JsonPropertyName("productName")] public string ProductName { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string? Barcode { get; set; }
    [JsonPropertyName("unit")] public string? Unit { get; set; }
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("stockBefore")] public decimal StockBefore { get; set; }
    [JsonPropertyName("costRate")] public decimal CostRate { get; set; }
    [JsonPropertyName("value")] public decimal Value { get; set; }
}

/// <summary>Reply of POST /stock-reductions/availability.</summary>
public class StockAvailabilityReply
{
    [JsonPropertyName("items")] public List<StockAvailability> Items { get; set; } = new();
}

public class StockAvailability
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("onHand")] public decimal OnHand { get; set; }
    [JsonPropertyName("reserved")] public decimal Reserved { get; set; }
    [JsonPropertyName("available")] public decimal Available { get; set; }
}
