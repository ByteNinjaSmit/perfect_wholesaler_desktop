using POS.Client.Helpers;

namespace POS.Client.Models;

public class PurchasePrintData
{
    public string   FirmName    { get; set; } = "Perfect Wholesaler";
    public string   FirmAddress   { get; set; } = "123, Main Market Road, Pune, Maharashtra 411001";
    public string   FirmPhone     { get; set; } = "+91 98765 43210";
    public string   FirmGstin     { get; set; } = "27AADCB2230M1Z4";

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

    /// <summary>Public URL of the "Authorised Signatory" image (store or business).</summary>
    public string  SignatureUrl   { get; set; } = string.Empty;
    public bool    HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);

    public string AmountInWords => AmountToWords.Convert(GrandTotal);
}
