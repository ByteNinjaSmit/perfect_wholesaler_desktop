namespace POS.Client.Models;

public class SaleInvoice
{
    public int Id { get; set; }
    public string BillNo { get; set; } = string.Empty;
    public DateTime BillDate { get; set; } = DateTime.Now;
    public string BillType { get; set; } = "Cash";
    public DateTime? DueDate { get; set; }
    public bool IsWholesale { get; set; }
    public bool IsCredit { get; set; }

    public int? CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerMarathiName { get; set; } = string.Empty;
    public string CustomerAddress { get; set; } = string.Empty;
    public string CustomerMobile { get; set; } = string.Empty;
    public string CustomerAadhar { get; set; } = string.Empty;
    public string CustomerGstin { get; set; } = string.Empty;

    public string RefBillPerson { get; set; } = string.Empty;
    public string RefBillNo { get; set; } = string.Empty;
    public string Narration { get; set; } = string.Empty;

    public decimal TotalQty { get; set; }
    public decimal TotalMrp { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Cess { get; set; }
    public decimal LineDiscountPercent { get; set; }
    public decimal LineDiscountAmount { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal RoundOff { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal ReceivedAmount { get; set; }
    public decimal ReturnAmount { get; set; }

    public List<SaleInvoiceItem> Items { get; set; } = new();
}
