using System.Text.Json.Serialization;
using POS.Client.Helpers;

namespace POS.Client.Models;

public class PurchaseInvoice
{
    public int Id { get; set; }

    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BillNo { get; set; } = string.Empty;
    public DateTime BillDate { get; set; } = DateTime.Now;
    public string StateType { get; set; } = "Within State";

    public int? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierMarathiName { get; set; } = string.Empty;
    public string SupplierAddress { get; set; } = string.Empty;
    public string SupplierMobile { get; set; } = string.Empty;
    public string SupplierGstin { get; set; } = string.Empty;

    public string RefBillPerson { get; set; } = string.Empty;
    public string RefBillNo { get; set; } = string.Empty;

    public decimal TaxableAmount { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }
    public decimal TotalDiscount { get; set; }
    public decimal LineDiscountPercent { get; set; }
    public decimal LineDiscountAmount { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal RoundOff { get; set; }
    public decimal GrandTotal { get; set; }
    public string BillType { get; set; } = "Credit";

    public List<PurchaseInvoiceItem> Items { get; set; } = new();
}
