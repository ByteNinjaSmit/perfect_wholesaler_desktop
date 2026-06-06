namespace POS.Client.Models;

public class PurchaseInvoiceItem
{
    public int No { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Batch { get; set; } = string.Empty;
    public string Size { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public decimal Rate { get; set; }
    public decimal GstPercent { get; set; }
    public decimal RateWithGst { get; set; }
    public decimal MarginPercent { get; set; }
    public decimal Mrp { get; set; }
    public decimal RetailRate { get; set; }
    public decimal WholesaleRate { get; set; }
    public decimal CreditRate { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TotalAmount { get; set; }
}
