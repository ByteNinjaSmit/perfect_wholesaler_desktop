namespace POS.Client.Models;

public class SaleInvoiceItem
{
    public int No { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public decimal FreeQty { get; set; }
    public decimal Mrp { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxableRate { get; set; }
    public decimal GstPercent { get; set; }
    public decimal RateWithGst { get; set; }
    public decimal TotalTaxable { get; set; }
    public decimal TotalMrp { get; set; }
    public decimal TotalAmount { get; set; }
}
