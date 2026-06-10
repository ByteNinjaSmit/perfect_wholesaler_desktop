namespace POS.Client.Models;

public class SalesPrintData
{
    public string   FirmName      { get; set; } = "Perfect Wholesaler";
    public string   FirmAddress   { get; set; } = string.Empty;
    public string   FirmPhone     { get; set; } = string.Empty;
    public string   FirmGstin     { get; set; } = string.Empty;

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
}
