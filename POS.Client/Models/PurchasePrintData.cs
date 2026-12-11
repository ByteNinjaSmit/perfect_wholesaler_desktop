using POS.Client.Helpers;

namespace POS.Client.Models;

public class PurchasePrintData
{
    public string   FirmName    { get; set; } = "Perfect Wholesaler";
    public string   FirmAddress   { get; set; } = PrintBranding.BusinessAddress;
    public string   FirmPhone     { get; set; } = PrintBranding.BusinessPhone;
    public string   FirmGstin     { get; set; } = PrintBranding.BusinessGstin;
    public string   FirmEmail     { get; set; } = PrintBranding.BusinessEmail;
    /// <summary>Server id of the saved document; empty (previews, test prints) = no balance lookup.</summary>
    public string   DocumentId    { get; set; } = string.Empty;
    /// <summary>Bill-level discount for the A4 bill; null = <c>TotalDiscount</c>.</summary>
    public decimal? BillDiscount  { get; set; }
    /// <summary>Money paid when the bill was made.</summary>
    public decimal? PaidAtBilling { get; set; }
    /// <summary>Whole GST of the bill; null = derived from the item lines.</summary>
    public decimal? GstAmount     { get; set; }

    public string   BillNo    { get; set; } = string.Empty;
    public DateTime BillDate  { get; set; } = DateTime.Now;
    public string   BillType  { get; set; } = string.Empty;
    public string   StateType { get; set; } = string.Empty;

    public string   SupplierName    { get; set; } = string.Empty;
    public string   SupplierAddress { get; set; } = string.Empty;
    public string   SupplierMobile  { get; set; } = string.Empty;
    public string   SupplierGstin   { get; set; } = string.Empty;

    public string   RefBillPerson { get; set; } = string.Empty;
    public string   RefBillNo     { get; set; } = string.Empty;

    public List<PurchaseInvoiceItem> Items { get; set; } = new();

    public decimal TaxableAmount  { get; set; }
    public decimal Sgst           { get; set; }
    public decimal Igst           { get; set; }
    public decimal TotalDiscount  { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal RoundOff       { get; set; }
    public decimal GrandTotal     { get; set; }
    public decimal TotalQty       { get; set; }

    /// <summary>Franchise bills: dated payment legs + Total / Paid / Due + tender summary; null / no legs hides the printed block.</summary>
    public PaymentHistorySummary? Payments { get; set; }
    public bool HasPayments => Payments is { HasLegs: true };

    /// <summary>Public URL of the "Authorised Signatory" image (store or business).</summary>
    public string  SignatureUrl   { get; set; } = string.Empty;
    public bool    HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);

    public string AmountInWords => AmountToWords.Convert(GrandTotal);
}
