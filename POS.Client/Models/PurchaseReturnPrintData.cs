using POS.Client.Helpers;

namespace POS.Client.Models;

// A4 debit-note print payload for a purchase return.
public class PurchaseReturnPrintData
{
    public string FirmName    { get; set; } = "Perfect Wholesaler";
    public string FirmAddress { get; set; } = PrintBranding.BusinessAddress;
    public string FirmPhone   { get; set; } = PrintBranding.BusinessPhone;
    public string FirmGstin   { get; set; } = PrintBranding.BusinessGstin;
    public string FirmEmail   { get; set; } = PrintBranding.BusinessEmail;
    /// <summary>Server id of the saved return; empty = no balance lookup.</summary>
    public string DocumentId  { get; set; } = string.Empty;
    /// <summary>Bill-level discount taken off the returned value.</summary>
    public decimal BillDiscount { get; set; }

    public string   ReturnNo   { get; set; } = string.Empty;
    public DateTime ReturnDate { get; set; } = DateTime.Now;
    public string   OriginalBillNo { get; set; } = string.Empty;
    public string   ReturnCategory { get; set; } = string.Empty;
    public string   ReasonCode     { get; set; } = string.Empty;
    public string   Reason         { get; set; } = string.Empty;

    public string SupplierName    { get; set; } = string.Empty;
    public string SupplierMobile  { get; set; } = string.Empty;
    public string SupplierGstin   { get; set; } = string.Empty;
    public string SupplierAddress { get; set; } = string.Empty;

    public string SettlementType { get; set; } = string.Empty;

    public List<PurchaseReturnPrintRow> Items { get; set; } = new();

    public decimal TaxableAmount { get; set; }
    public decimal Sgst          { get; set; }
    public decimal Cgst          { get; set; }
    public decimal RoundOff      { get; set; }
    public decimal GrandTotal    { get; set; }
    public decimal TotalQty      { get; set; }

    /// <summary>Public URL of the "Authorised Signatory" image (store or business).</summary>
    public string SignatureUrl { get; set; } = string.Empty;
    public bool   HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);

    public string AmountInWords => AmountToWords.Convert(GrandTotal);
}

public class PurchaseReturnPrintRow
{
    public string Unit { get; set; } = string.Empty;
    /// <summary>Value before GST and its GST; null when the return carries no GST breakup.</summary>
    public decimal? Taxable { get; set; }
    public decimal Gst { get; set; }
    public decimal GstPercent { get; set; }
    public int     No          { get; set; }
    public string  ProductName { get; set; } = string.Empty;
    public decimal Qty         { get; set; }
    public decimal Mrp         { get; set; }
    public decimal Rate        { get; set; }
    public decimal Amount      { get; set; }
}
