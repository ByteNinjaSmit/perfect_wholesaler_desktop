namespace POS.Client.Models;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string HsnCode { get; set; } = string.Empty;
    public decimal Mrp { get; set; }
    public decimal RetailRate { get; set; }
    public decimal WholesaleRate { get; set; }
    public decimal CreditRate { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxableRate { get; set; }
    public int Stock { get; set; }
    public string Batch { get; set; } = string.Empty;
    public string Size { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool IsNegativeStock => Stock < 0;
}
