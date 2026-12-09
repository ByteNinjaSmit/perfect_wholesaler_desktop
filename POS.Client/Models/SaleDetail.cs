using System;
using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

/// <summary>
/// Full sale returned by GET /sales/:id (header + line items). Shaped to the
/// backend response so it can be loaded back into the entry form for viewing.
/// </summary>
public class SaleDetail
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("storeId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string StoreId { get; set; } = string.Empty;

    [JsonPropertyName("billNo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BillNo { get; set; } = string.Empty;

    [JsonPropertyName("billDate")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime BillDate { get; set; } = DateTime.Now;

    [JsonPropertyName("billType")]
    public string BillType { get; set; } = "invoice";

    [JsonPropertyName("status")]
    public string Status { get; set; } = "confirmed";

    [JsonPropertyName("isWholesale")]
    public bool IsWholesale { get; set; }

    [JsonPropertyName("isCredit")]
    public bool IsCredit { get; set; }

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; } = "cash";

    [JsonPropertyName("paymentStatus")]
    public string PaymentStatus { get; set; } = "unpaid";   // unpaid | partial | paid

    [JsonPropertyName("paidAmount")]
    public decimal PaidAmount { get; set; }

    /// <summary>
    /// Unpaid exchange differences a sale return left on this bill (customer owes it on
    /// account). Collected through the same Settlement / Receive Payment flow.
    /// </summary>
    [JsonPropertyName("exchangeDueAmount")]
    public decimal ExchangeDueAmount { get; set; }

    /// <summary>
    /// Settled payment legs (cash / upi / credit). Empty for a single-tender
    /// sale — fall back to <see cref="PaymentMethod"/> + <see cref="PaidAmount"/>.
    /// </summary>
    [JsonPropertyName("paymentSplits")]
    public List<SalePaymentSplit> PaymentSplits { get; set; } = new();

    /// <summary>
    /// Franchise sales only: every payment received against the bill with the Cash &amp; Bank
    /// account it landed in (at billing + later settlements), oldest first. Empty otherwise.
    /// </summary>
    [JsonPropertyName("paymentLegs")]
    public List<FranchisePaymentLeg> PaymentLegs { get; set; } = new();

    [JsonPropertyName("returnAmount")]
    public decimal ReturnAmount { get; set; }

    [JsonPropertyName("freightCharges")]
    public decimal FreightCharges { get; set; }

    [JsonPropertyName("customerMarathiName")]
    public string CustomerMarathiName { get; set; } = string.Empty;

    [JsonPropertyName("customerAadhar")]
    public string CustomerAadhar { get; set; } = string.Empty;

    [JsonPropertyName("salesmanId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SalesmanId { get; set; } = string.Empty;

    [JsonPropertyName("salesmanCode")]
    public string SalesmanCode { get; set; } = string.Empty;

    [JsonPropertyName("salesmanName")]
    public string SalesmanName { get; set; } = string.Empty;

    [JsonPropertyName("refBillPerson")]
    public string RefBillPerson { get; set; } = string.Empty;

    [JsonPropertyName("refBillNo")]
    public string RefBillNo { get; set; } = string.Empty;

    [JsonPropertyName("narration")]
    public string Narration { get; set; } = string.Empty;

    [JsonPropertyName("customer")]
    public SaleCustomerNested? Customer { get; set; }

    [JsonPropertyName("summary")]
    public SaleSummaryNested? Summary { get; set; }

    [JsonPropertyName("items")]
    public List<SaleDetailItem> Items { get; set; } = new();

    // ── Settlement projections (client-derived) ──

    /// <summary>Payment history of this bill (legs + Total / Paid / Due / Status + tender summary) for the shared panel.</summary>
    [JsonIgnore]
    public PaymentHistorySummary PaymentHistory =>
        PaymentHistorySummary.Build(BillTotal, PaidAmount, PaymentStatus, PaymentLegs);

    /// <summary>Effective bill total — grand total, falling back to final amount.</summary>
    [JsonIgnore]
    public decimal BillTotal =>
        Summary == null ? 0 : (Summary.GrandTotal > 0 ? Summary.GrandTotal : Summary.FinalAmount);

    /// <summary>Outstanding receivable on this bill incl. unpaid exchange differences (never negative).</summary>
    [JsonIgnore]
    public decimal AmountDue => Math.Max(0, decimal.Round(BillTotal + ExchangeDueAmount - PaidAmount, 2));

    /// <summary>
    /// True when this invoice still owes money and can be settled — a confirmed
    /// invoice (not estimate/cancelled/draft) with a positive due.
    /// </summary>
    [JsonIgnore]
    public bool HasPendingDue =>
        AmountDue > 0.01m
        && string.Equals(BillType, "invoice", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Status, "confirmed", StringComparison.OrdinalIgnoreCase);
}

public class SaleDetailItem
{
    // productId may be a populated object { _id, name, ... } or a plain id string.
    [JsonPropertyName("productId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("productName")] public string  ProductName { get; set; } = string.Empty;
    [JsonPropertyName("unit")]        public string  Unit        { get; set; } = string.Empty;
    [JsonPropertyName("qty")]         public decimal Qty         { get; set; }
    [JsonPropertyName("freeQty")]     public decimal FreeQty     { get; set; }
    [JsonPropertyName("mrp")]         public decimal Mrp         { get; set; }
    [JsonPropertyName("rate")]        public decimal Rate        { get; set; }   // pre-GST taxable rate
    [JsonPropertyName("retailRate")]  public decimal RetailRate  { get; set; }   // rate incl GST
    [JsonPropertyName("wholesaleRate")] public decimal WholesaleRate { get; set; } // wholesale rate
    [JsonPropertyName("gstPercent")]  public decimal GstPercent  { get; set; }
    [JsonPropertyName("discountPercent")] public decimal DiscountPercent { get; set; }
    [JsonPropertyName("discountAmount")]  public decimal DiscountAmount  { get; set; }
    [JsonPropertyName("taxableAmount")]   public decimal TaxableAmount   { get; set; }
    [JsonPropertyName("gstAmount")]       public decimal GstAmount       { get; set; }
    [JsonPropertyName("totalAmount")]     public decimal TotalAmount     { get; set; }
}
