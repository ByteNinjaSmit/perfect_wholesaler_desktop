using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

public class CreatePurchaseRequest
{
    [JsonPropertyName("supplierId")]
    public string? SupplierId { get; set; }

    [JsonPropertyName("supplierName")]
    public string? SupplierName { get; set; }

    [JsonPropertyName("supplierMarathiName")]
    public string? SupplierMarathiName { get; set; }

    [JsonPropertyName("supplierAddress")]
    public string? SupplierAddress { get; set; }

    [JsonPropertyName("supplierMobile")]
    public string? SupplierMobile { get; set; }

    [JsonPropertyName("supplierGstin")]
    public string? SupplierGstin { get; set; }

    [JsonPropertyName("referenceNumber")]
    public string? ReferenceNumber { get; set; }

    [JsonPropertyName("billDate")]
    public string? BillDate { get; set; }

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; } = "credit";

    [JsonPropertyName("storeId")]
    public string? StoreId { get; set; }

    [JsonPropertyName("source")]
    public string Source { get; set; } = "external";

    [JsonPropertyName("gstStateType")]
    public string GstStateType { get; set; } = "Within State";

    [JsonPropertyName("refBillPerson")]
    public string? RefBillPerson { get; set; }

    [JsonPropertyName("refBillNo")]
    public string? RefBillNo { get; set; }

    [JsonPropertyName("overallDiscountPercent")]
    public decimal OverallDiscountPercent { get; set; }

    [JsonPropertyName("overallDiscountAmount")]
    public decimal OverallDiscountAmount { get; set; }

    [JsonPropertyName("freightCharges")]
    public decimal FreightCharges { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("items")]
    public List<CreatePurchaseItemRequest> Items { get; set; } = new();
}

public class CreatePurchaseItemRequest
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("freeQty")]
    public decimal FreeQty { get; set; }

    [JsonPropertyName("rateWithoutGST")]
    public decimal RateWithoutGST { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("wholesaleRate")]
    public decimal WholesaleRate { get; set; }
}
