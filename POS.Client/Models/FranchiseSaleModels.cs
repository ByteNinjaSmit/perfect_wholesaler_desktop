using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

// ════════════════════════════════════════════════════════════════════════
// Franchise Sale (Warehouse → Store sale at wholesale rate).
//
// Mirrors the Sale Invoice payload but with a buyer franchise/store header
// instead of a customer. Reuses SaleItemPayload / SaleSummaryPayload /
// SalePaymentSplit / SaleDetail to avoid duplicating the line + summary shapes.
// ════════════════════════════════════════════════════════════════════════

// One row of GET /franchise-sales (today's-sales panel).
public class FranchiseSaleListItem
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BillNo { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime BillDate { get; set; } = DateTime.Now;
    public string BillType { get; set; } = "invoice";

    [JsonPropertyName("status")]
    public string Status { get; set; } = "confirmed";

    public bool IsCredit { get; set; }
    public string PaymentMethod { get; set; } = "cash";

    // Buyer franchise/store. Server nests under "franchise": { name } and also
    // populates "storeId": { _id, name } — read whichever arrives.
    public string FranchiseName { get; set; } = string.Empty;

    [JsonPropertyName("franchise")]
    public FranchiseNested? FranchiseObj
    {
        set { if (value != null && !string.IsNullOrWhiteSpace(value.Name)) FranchiseName = value.Name; }
    }

    [JsonPropertyName("storeId")]
    public NamedRef? StoreRef
    {
        set { if (value != null && string.IsNullOrWhiteSpace(FranchiseName)) FranchiseName = value.Name; }
    }

    public decimal GrandTotal { get; set; }

    [JsonPropertyName("summary")]
    public SaleSummaryNested? SummaryObj
    {
        set
        {
            if (value == null) return;
            GrandTotal = value.GrandTotal > 0 ? value.GrandTotal : value.FinalAmount;
        }
    }

    /// <summary>Money received so far against this bill (list rows carry the sale doc's paidAmount).</summary>
    [JsonPropertyName("paidAmount")]
    public decimal Paid { get; set; }

    /// <summary>Server payment status: unpaid | partial | paid.</summary>
    [JsonPropertyName("paymentStatus")]
    public string PaymentStatus { get; set; } = string.Empty;

    /// <summary>Outstanding on this bill (never negative; zero when cancelled).</summary>
    [JsonIgnore]
    public decimal Due => FranchiseAccountMath.Due(GrandTotal, Paid, Status);

    [JsonIgnore]
    public bool HasDue => Due > 0m;

    /// <summary>Row-level eligibility of the Receive action: a confirmed invoice that still owes money (never cancelled / estimate / held).</summary>
    [JsonIgnore]
    public bool IsReceivable => HasDue
        && string.Equals(BillType, "invoice", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Status, "confirmed", StringComparison.OrdinalIgnoreCase);

    // Compact single-line label for the Today's-Sales panel.
    [JsonIgnore]
    public string DisplayLine
    {
        get
        {
            string type = string.Equals(BillType, "estimate", StringComparison.OrdinalIgnoreCase)
                ? "[E] FR.SALE" : "FR.SALE";
            string namePart = string.IsNullOrWhiteSpace(FranchiseName) ? string.Empty : $" {FranchiseName}";
            return $"({type})Bill No: {BillNo}{namePart} DT:. {BillDate:dd/MM/yy hh:mm tt} Rs.{GrandTotal:0.##}";
        }
    }
}

public class FranchiseNested
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
}

// Shape sent to POST /franchise-sales. Reuses the sale line + summary + split shapes.
public class CreateFranchiseSaleRequest
{
    [JsonPropertyName("warehouseId")]
    public string WarehouseId { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    public string StoreId { get; set; } = string.Empty;

    [JsonPropertyName("dueDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DueDate { get; set; }

    [JsonPropertyName("isCredit")]
    public bool IsCredit { get; set; }

    [JsonPropertyName("narration")]
    public string Narration { get; set; } = string.Empty;

    [JsonPropertyName("freightCharges")]
    public decimal FreightCharges { get; set; }

    [JsonPropertyName("billDate")]
    public string BillDate { get; set; } = string.Empty;

    [JsonPropertyName("billType")]
    public string BillType { get; set; } = "invoice";

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; } = "cash";

    [JsonPropertyName("paidAmount")]
    public decimal PaidAmount { get; set; }

    [JsonPropertyName("paymentSplits")]
    public List<SalePaymentSplit> PaymentSplits { get; set; } = new();

    [JsonPropertyName("returnAmount")]
    public decimal ReturnAmount { get; set; }

    [JsonPropertyName("totalMrp")]
    public decimal TotalMrp { get; set; }

    [JsonPropertyName("items")]
    public List<SaleItemPayload> Items { get; set; } = new();

    [JsonPropertyName("summary")]
    public SaleSummaryPayload Summary { get; set; } = new();

    [JsonPropertyName("status")]
    public string Status { get; set; } = "confirmed";
}

// Lean parse of POST /franchise-sales response.
public class FranchiseSaleCreateResult
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BillNo { get; set; } = string.Empty;

    [JsonPropertyName("refNo")]
    public string RefNo { get; set; } = string.Empty;
}
