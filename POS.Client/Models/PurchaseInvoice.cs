using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

public class PurchaseInvoice
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("referenceNumber")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BillNo { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime BillDate { get; set; } = DateTime.Now;
    public string StateType { get; set; } = "Within State";
    public string Status { get; set; } = "confirmed";

    public int? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierMarathiName { get; set; } = string.Empty;
    public string SupplierAddress { get; set; } = string.Empty;
    public string SupplierMobile { get; set; } = string.Empty;
    public string SupplierGstin { get; set; } = string.Empty;

    public string RefBillPerson { get; set; } = string.Empty;
    public string RefBillNo { get; set; } = string.Empty;

    public decimal TaxableAmount { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }

    // Combined GST amount for the reports grid (server summary.gstAmount).
    public decimal GstAmount { get; set; }

    // Store name for the reports grid — populated client-side from the store list.
    [JsonIgnore]
    public string StoreDisplayName { get; set; } = string.Empty;

    public decimal TotalDiscount { get; set; }
    public decimal LineDiscountPercent { get; set; }
    public decimal LineDiscountAmount { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal RoundOff { get; set; }
    public decimal GrandTotal { get; set; }
    public string BillType { get; set; } = "Credit";

    public List<PurchaseInvoiceItem> Items { get; set; } = new();

    // Payments to the supplier (detail view only): paid so far, server status and the dated payment trail.
    [JsonIgnore] public decimal PaidAmount { get; set; }
    [JsonIgnore] public string PaymentStatus { get; set; } = string.Empty;
    [JsonIgnore] public List<FranchisePaymentLeg> PaymentLegs { get; set; } = new();

    /// <summary>Payment history of this purchase (legs + Total / Paid / Due / Status + tender summary) for the shared panel.</summary>
    [JsonIgnore]
    public PaymentHistorySummary PaymentHistory => PaymentHistorySummary.Build(GrandTotal, PaidAmount, PaymentStatus, PaymentLegs);

    [JsonIgnore]
    public string DisplayLine
    {
        get
        {
            string namePart = !string.IsNullOrWhiteSpace(SupplierName) ? $" {SupplierName}" : string.Empty;
            return $"(PUR)Bill No: {BillNo}{namePart} DT:. {BillDate:dd/MM/yy hh:mm tt} Rs.{GrandTotal:0.##}";
        }
    }
}
