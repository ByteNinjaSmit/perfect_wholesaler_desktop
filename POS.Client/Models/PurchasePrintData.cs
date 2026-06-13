using POS.Client.Helpers;

namespace POS.Client.Models;

public class PurchasePrintData
{
    public string   FirmName    { get; set; } = "Perfect Wholesaler";
    public string   FirmAddress { get; set; } = string.Empty;
    public string   FirmPhone   { get; set; } = string.Empty;
    public string   FirmGstin   { get; set; } = string.Empty;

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

    public string AmountInWords => AmountToWords.Convert(GrandTotal);
}
