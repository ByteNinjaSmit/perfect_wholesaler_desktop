using System.Text.Json.Serialization;
using POS.Client.Constants;

namespace POS.Client.Models;

// Central warehouse (GET /warehouse → single object for the business).
public class Warehouse
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    public override string ToString() => Name;

    // Populated on the warehouse settings screen; ignored by transfer callers.
    [JsonPropertyName("address")]
    public EntityAddress Address { get; set; } = new();

    [JsonPropertyName("contact")]
    public EntityContact Contact { get; set; } = new();

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;
}

// One line sent inside CreateTransferRequest.items.
public class TransferItemRequest
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("batchId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BatchId { get; set; }

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("purchaseRate")]
    public decimal PurchaseRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }
}

// Payload for POST /transfers.
public class CreateTransferRequest
{
    [JsonPropertyName("warehouseId")]
    public string WarehouseId { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    public string StoreId { get; set; } = string.Empty;

    [JsonPropertyName("items")]
    public List<TransferItemRequest> Items { get; set; } = new();

    [JsonPropertyName("notes")]
    public string Notes { get; set; } = string.Empty;
}

// Payload for PATCH /transfers/:id/return.
public class ReturnTransferRequest
{
    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

// Lean parse of POST /transfers — the create response returns raw ObjectId strings
// for storeId/warehouseId (not populated), so we only read the always-safe scalars.
public class TransferCreateResult
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("transferNo")]
    public int TransferNo { get; set; }

    [JsonPropertyName("refNo")]
    public string RefNo { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    public string DisplayRef => string.IsNullOrWhiteSpace(RefNo) ? $"#{TransferNo}" : RefNo;
}

// Populated reference { _id, name } used for storeId / warehouseId on list rows.
// Also accepts a bare id string (create/update responses) via NamedRefConverter.
[System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.NamedRefConverter))]
public class NamedRef
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

// What "Return to warehouse" needs to know, from a history row or the full document.
public interface ITransferSummary
{
    string Id { get; }
    string DisplayRef { get; }
    string StoreName { get; }
    string WarehouseName { get; }
    decimal TotalQty { get; }
    bool CanReturn { get; }
}

// One row of GET /transfers (paginated, lean + populated store/warehouse).
public class TransferListItem : ITransferSummary
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("transferNo")]
    public int TransferNo { get; set; }

    [JsonPropertyName("refNo")]
    public string RefNo { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("totalQty")]
    public decimal TotalQty { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }

    [JsonPropertyName("notes")]
    public string Notes { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    public NamedRef? Store { get; set; }

    [JsonPropertyName("warehouseId")]
    public NamedRef? Warehouse { get; set; }

    [JsonPropertyName("createdAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? CreatedAt { get; set; }

    // ── Binding-friendly projections ──
    public string StoreName     => Store?.Name ?? "—";
    public string WarehouseName => Warehouse?.Name ?? "—";
    public string DisplayRef    => string.IsNullOrWhiteSpace(RefNo) ? $"#{TransferNo}" : RefNo;
    public string CreatedDisplay => CreatedAt?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? string.Empty;

    public string StatusLabel => TransferStatuses.Label(Status);

    // Workflow gates — drive action-button visibility in the history grid.
    public bool CanDispatch => Status == TransferStatuses.Created;
    public bool CanComplete => Status == TransferStatuses.Dispatched;
    public bool CanCancel   => Status is TransferStatuses.Created or TransferStatuses.Dispatched;
    public bool CanReturn   => Status == TransferStatuses.Completed;
}

// User reference the API returns either as a bare id string (unpopulated) or a
// populated object ({ _id, name, username, email }). The converter normalises both shapes.
[JsonConverter(typeof(Helpers.UserRefConverter))]
public class UserRef
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("username")]
    public string Username { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    public string Display => string.IsNullOrWhiteSpace(Name) ? Username : Name;
}

// Populated product reference on a transfer detail line.
public class TransferProductRef
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;
}

// One line of GET /transfers/:id (read-only detail view).
public class TransferDetailItem
{
    [JsonPropertyName("productId")]
    public TransferProductRef? Product { get; set; }

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("purchaseRate")]
    public decimal PurchaseRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    public string ProductName => Product?.Name ?? "—";
    public string Barcode     => Product?.Barcode ?? string.Empty;
    public string Unit        => Product?.Unit ?? string.Empty;
    public decimal Amount     => Qty * PurchaseRate;
}

// Full transfer document from GET /transfers/:id — read-only.
public class TransferDetail : ITransferSummary
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("transferNo")]
    public int TransferNo { get; set; }

    [JsonPropertyName("refNo")]
    public string RefNo { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("totalQty")]
    public decimal TotalQty { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }

    [JsonPropertyName("notes")]
    public string Notes { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    public NamedRef? Store { get; set; }

    [JsonPropertyName("warehouseId")]
    public NamedRef? Warehouse { get; set; }

    [JsonPropertyName("items")]
    public List<TransferDetailItem> Items { get; set; } = new();

    [JsonPropertyName("createdBy")]
    public UserRef? CreatedBy { get; set; }

    [JsonPropertyName("createdAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? CreatedAt { get; set; }

    [JsonPropertyName("dispatchedAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? DispatchedAt { get; set; }

    [JsonPropertyName("completedAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? CompletedAt { get; set; }

    [JsonPropertyName("cancelledAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? CancelledAt { get; set; }

    // Set once the goods were returned to the warehouse; absent on older servers.
    [JsonPropertyName("returnedAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? ReturnedAt { get; set; }

    [JsonPropertyName("returnedBy")]
    public UserRef? ReturnedBy { get; set; }

    [JsonPropertyName("returnReason")]
    public string? ReturnReason { get; set; }

    // ── Binding projections ──
    public string DisplayRef     => string.IsNullOrWhiteSpace(RefNo) ? $"#{TransferNo}" : RefNo;
    public string StoreName      => Store?.Name ?? "—";
    public string WarehouseName  => Warehouse?.Name ?? "—";
    public string CreatedByName  => CreatedBy?.Display ?? "—";
    public string CreatedDisplay => CreatedAt?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? "—";
    public string StatusLabel => TransferStatuses.Label(Status);
    public bool CanReturn  => Status == TransferStatuses.Completed;
    public bool IsReturned => Status == TransferStatuses.Returned;
    // A bare id (unpopulated user) has no name to show.
    public string ReturnedByName => string.IsNullOrWhiteSpace(ReturnedBy?.Display) ? "—" : ReturnedBy.Display;
    public string ReturnedDisplay => ReturnedAt?.ToLocalTime().ToString("dd-MMM-yyyy hh:mm tt") ?? "—";
    public string ReturnReasonText => string.IsNullOrWhiteSpace(ReturnReason) ? "—" : ReturnReason;
}
