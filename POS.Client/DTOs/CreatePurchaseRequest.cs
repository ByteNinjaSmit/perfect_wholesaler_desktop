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

    /// <summary>
    /// Split payment legs (cash | upi | bank). Omitted when null/empty so the server keeps the
    /// legacy single <see cref="PaymentMethod"/> behaviour (Zod rejects JSON null).
    /// </summary>
    [JsonPropertyName("paymentSplits")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PurchasePaymentSplit>? PaymentSplits { get; set; }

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

/// <summary>One tender paid to the supplier at bill time. The unpaid remainder stays payable.</summary>
public class PurchasePaymentSplit
{
    /// <summary>cash | upi | bank (server enum).</summary>
    [JsonPropertyName("method")]
    public string Method { get; set; } = "cash";

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    /// <summary>Cash &amp; Bank account the money leaves from. Omitted when null (server picks the scope default).</summary>
    [JsonPropertyName("accountId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AccountId { get; set; }
}
