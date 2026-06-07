using System.Text.Json.Serialization;

namespace POS.Client.Models;

public class SaleInvoice
{
    public string Id { get; set; } = string.Empty;
    public string StoreId { get; set; } = string.Empty;
    public string BillNo { get; set; } = string.Empty;
    public DateTime BillDate { get; set; } = DateTime.Now;
    public string BillType { get; set; } = "invoice";
    public DateTime? DueDate { get; set; }
    public bool IsWholesale { get; set; }
    public bool IsCredit { get; set; }
    public bool IsOnline { get; set; }

    // Customer info
    public string CustomerEnglishName { get; set; } = string.Empty;
    public string CustomerMarathiName { get; set; } = string.Empty;
    public string CustomerAddress { get; set; } = string.Empty;
    public string CustomerMobile { get; set; } = string.Empty;
    public string CustomerAadhar { get; set; } = string.Empty;
    public string CustomerGstin { get; set; } = string.Empty;

    // References
    public string RefBillPerson { get; set; } = string.Empty;
    public string RefBillNo { get; set; } = string.Empty;
    public string Narration { get; set; } = string.Empty;

    // Totals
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

    // Payment
    public string PaymentMethod { get; set; } = "cash";
    public decimal ReceivedAmount { get; set; }
    public decimal ReturnAmount { get; set; }

    public List<SaleInvoiceItem> Items { get; set; } = new();
}

// Shape sent to POST /sales
public class CreateSaleRequest
{
    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }

    [JsonPropertyName("customer")]
    public SaleCustomerPayload Customer { get; set; } = new();

    [JsonPropertyName("customerMarathiName")]
    public string CustomerMarathiName { get; set; } = string.Empty;

    [JsonPropertyName("customerAadhar")]
    public string CustomerAadhar { get; set; } = string.Empty;

    [JsonPropertyName("dueDate")]
    public string? DueDate { get; set; }

    [JsonPropertyName("isCredit")]
    public bool IsCredit { get; set; }

    [JsonPropertyName("refBillPerson")]
    public string RefBillPerson { get; set; } = string.Empty;

    [JsonPropertyName("refBillNo")]
    public string RefBillNo { get; set; } = string.Empty;

    [JsonPropertyName("narration")]
    public string Narration { get; set; } = string.Empty;

    [JsonPropertyName("freightCharges")]
    public decimal FreightCharges { get; set; }

    [JsonPropertyName("billDate")]
    public string BillDate { get; set; } = string.Empty;

    [JsonPropertyName("billType")]
    public string BillType { get; set; } = "invoice";

    [JsonPropertyName("isWholesale")]
    public bool IsWholesale { get; set; }

    [JsonPropertyName("isOnline")]
    public bool IsOnline { get; set; }

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; } = "cash";

    [JsonPropertyName("paidAmount")]
    public decimal PaidAmount { get; set; }

    [JsonPropertyName("items")]
    public List<SaleItemPayload> Items { get; set; } = new();

    [JsonPropertyName("summary")]
    public SaleSummaryPayload Summary { get; set; } = new();
}

public class SaleCustomerPayload
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("mobile")]
    public string Mobile { get; set; } = string.Empty;

    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("gstin")]
    public string Gstin { get; set; } = string.Empty;
}

public class SaleItemPayload
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("freeQty")]
    public decimal FreeQty { get; set; }

    [JsonPropertyName("rate")]
    public decimal Rate { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("productName")]
    public string ProductName { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    [JsonPropertyName("cessPercent")]
    public decimal CessPercent { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("discountAmount")]
    public decimal DiscountAmount { get; set; }

    [JsonPropertyName("taxableAmount")]
    public decimal TaxableAmount { get; set; }

    [JsonPropertyName("gstAmount")]
    public decimal GstAmount { get; set; }

    [JsonPropertyName("cessAmount")]
    public decimal CessAmount { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }
}

public class SaleSummaryPayload
{
    [JsonPropertyName("subtotal")]
    public decimal Subtotal { get; set; }

    [JsonPropertyName("taxableAmount")]
    public decimal TaxableAmount { get; set; }

    [JsonPropertyName("gstAmount")]
    public decimal GstAmount { get; set; }

    [JsonPropertyName("cgstAmount")]
    public decimal CgstAmount { get; set; }

    [JsonPropertyName("sgstAmount")]
    public decimal SgstAmount { get; set; }

    [JsonPropertyName("cessAmount")]
    public decimal CessAmount { get; set; }

    [JsonPropertyName("discountAmount")]
    public decimal DiscountAmount { get; set; }

    [JsonPropertyName("overallDiscountPercent")]
    public decimal OverallDiscountPercent { get; set; }

    [JsonPropertyName("overallDiscountAmount")]
    public decimal OverallDiscountAmount { get; set; }

    [JsonPropertyName("totalDiscountAmount")]
    public decimal TotalDiscountAmount { get; set; }

    [JsonPropertyName("roundOff")]
    public decimal RoundOff { get; set; }

    [JsonPropertyName("finalAmount")]
    public decimal FinalAmount { get; set; }

    [JsonPropertyName("grandTotal")]
    public decimal GrandTotal { get; set; }
}
