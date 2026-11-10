using POS.Client.Helpers;

namespace POS.Client.Models;

public class SalesPrintData
{
    public string   FirmName      { get; set; } = "Perfect Wholesaler";
    public string   FirmAddress   { get; set; } = PrintBranding.BusinessAddress;
    public string   FirmPhone     { get; set; } = PrintBranding.BusinessPhone;
    public string   FirmGstin     { get; set; } = PrintBranding.BusinessGstin;

    public string   BillNo        { get; set; } = string.Empty;
    public DateTime BillDate      { get; set; } = DateTime.Now;
    public string   BillType      { get; set; } = string.Empty;

    public string   CustomerName    { get; set; } = string.Empty;
    public string   CustomerAddress { get; set; } = string.Empty;
    public string   CustomerMobile  { get; set; } = string.Empty;
    public string   CustomerGstin   { get; set; } = string.Empty;

    public List<SaleInvoiceItem> Items { get; set; } = new();

    public decimal TaxableAmount  { get; set; }
    public decimal Cgst           { get; set; }
    public decimal Sgst           { get; set; }

    /// <summary>Sum of line MRPs — only set when genuinely above the net total, so a
    /// bill with no MRP tracked renders with no MRP row at all.</summary>
    public decimal MrpTotal       { get; set; }
    /// <summary>MRP markdown already priced into each line's rate (MrpTotal minus the
    /// net total) — a separate step from <see cref="TotalDiscount"/> below.</summary>
    public decimal MrpDiscount    { get; set; }
    /// <summary>The bill-level discount actually subtracted from the net total — never
    /// the MRP markdown, which is shown as the MRP Total row + MrpDiscount instead.</summary>
    public decimal TotalDiscount  { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal RoundOff       { get; set; }
    public decimal GrandTotal     { get; set; }
    public decimal ReceivedAmount  { get; set; }
    public decimal ReturnAmount    { get; set; }
    public decimal CashAmount      { get; set; }
    public decimal BankAmount      { get; set; }
    public string  Narration       { get; set; } = string.Empty;
    public int     PrintCount      { get; set; } = 1;

    /// <summary>Public URL of the "Authorised Signatory" image (store or business).</summary>
    public decimal TotalQty        => Items.Sum(i => i.Qty);

    public string  SignatureUrl    { get; set; } = string.Empty;
    public bool    HasSignature => !string.IsNullOrWhiteSpace(SignatureUrl);

    public string AmountInWords => AmountToWords.Convert(GrandTotal);
}
