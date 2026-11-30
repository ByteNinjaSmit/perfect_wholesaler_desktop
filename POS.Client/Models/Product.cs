namespace POS.Client.Models;

public class Product
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string HsnCode { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public decimal Mrp { get; set; }
    public decimal RetailRate { get; set; }
    public decimal WholesaleRate { get; set; }
    public decimal CreditRate { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxableRate { get; set; }
    /// <summary>Last purchase rate (pre-GST) from the product pricing record; 0 when never purchased.</summary>
    public decimal PurchaseRate { get; set; }
    public int Stock { get; set; }
    /// <summary>Alert threshold: product is flagged on the Reorder Alerts report when stock is at or below this. 0 = no alert.</summary>
    public decimal ReorderLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsNegativeStock => Stock < 0;
}
