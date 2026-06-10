using System.Text.Json.Serialization;

namespace POS.Client.Models;

public class SaleForReturn
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("billNo")]
    public string BillNo { get; set; } = string.Empty;

    [JsonPropertyName("billDate")]
    public DateTime BillDate { get; set; }

    [JsonPropertyName("customer")]
    public SaleCustomerNested? Customer { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    public decimal GrandTotal { get; set; }

    [JsonPropertyName("summary")]
    public SaleSummaryNested? SummaryObj
    {
        set
        {
            if (value == null) return;
            GrandTotal = value.GrandTotal > 0 ? value.GrandTotal : value.FinalAmount;
        }
    }

    [JsonPropertyName("items")]
    public List<SaleForReturnItem> Items { get; set; } = new();
}

public class SaleForReturnItem
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("productId")]
    public SaleReturnProductInfo? ProductInfo { get; set; }

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }

    [JsonPropertyName("rate")]
    public decimal Rate { get; set; }

    [JsonPropertyName("retailRate")]
    public decimal RetailRate { get; set; }

    [JsonPropertyName("mrp")]
    public decimal Mrp { get; set; }

    [JsonPropertyName("gstPercent")]
    public decimal GstPercent { get; set; }

    [JsonPropertyName("discountPercent")]
    public decimal DiscountPercent { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }

    [JsonPropertyName("returnedQty")]
    public decimal ReturnedQty { get; set; }

    [JsonPropertyName("remainingQty")]
    public decimal RemainingQty { get; set; }
}

public class SaleReturnProductInfo
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("barcode")]
    public string Barcode { get; set; } = string.Empty;

    [JsonPropertyName("unit")]
    public string Unit { get; set; } = string.Empty;
}

public class CreateSaleReturnRequest
{
    [JsonPropertyName("originalSaleId")]
    public string OriginalSaleId { get; set; } = string.Empty;

    [JsonPropertyName("returnMode")]
    public string ReturnMode { get; set; } = "refund";

    [JsonPropertyName("returnType")]
    public string ReturnType { get; set; } = "invoice";

    [JsonPropertyName("items")]
    public List<SaleReturnItemRequest> Items { get; set; } = new();

    [JsonPropertyName("settlement")]
    public SaleReturnSettlementRequest Settlement { get; set; } = new();

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("reasonCode")]
    public string? ReasonCode { get; set; }

    [JsonPropertyName("referenceNumber")]
    public string? ReferenceNumber { get; set; }

    [JsonPropertyName("returnDate")]
    public string? ReturnDate { get; set; }
}

public class SaleReturnItemRequest
{
    [JsonPropertyName("productId")]
    public string ProductId { get; set; } = string.Empty;

    [JsonPropertyName("qty")]
    public decimal Qty { get; set; }
}

public class SaleReturnSettlementRequest
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "cash";

    [JsonPropertyName("direction")]
    public string Direction { get; set; } = "refund_to_customer";

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }
}
