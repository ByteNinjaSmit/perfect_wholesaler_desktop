using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Per-product sales summary row (net of GST, net of returns).</summary>
public class ProductSalesRow
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("qtySold")] public decimal QtySold { get; set; }
    [JsonPropertyName("revenue")] public decimal Revenue { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }
    [JsonPropertyName("profit")] public decimal Profit { get; set; }
    [JsonPropertyName("avgSellingPrice")] public decimal AvgSellingPrice { get; set; }
    [JsonPropertyName("avgMarginPct")] public decimal AvgMarginPct { get; set; }
}

/// <summary>Per-product purchase summary row.</summary>
public class ProductPurchaseRow
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("qtyPurchased")] public decimal QtyPurchased { get; set; }
    [JsonPropertyName("purchaseAmount")] public decimal PurchaseAmount { get; set; }
    [JsonPropertyName("avgRate")] public decimal AvgRate { get; set; }
    [JsonPropertyName("billCount")] public int BillCount { get; set; }
    [JsonPropertyName("supplierCount")] public int SupplierCount { get; set; }
}

/// <summary>One flattened transfer line.</summary>
public class TransferReportRow
{
    [JsonPropertyName("transferId")] public string TransferId { get; set; } = string.Empty;
    [JsonPropertyName("transferNo")] public int TransferNo { get; set; }
    [JsonPropertyName("refNo")] public string RefNo { get; set; } = string.Empty;
    [JsonPropertyName("productName")] public string ProductName { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("storeName")] public string StoreName { get; set; } = string.Empty;
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] [JsonPropertyName("date")] public DateTime? Date { get; set; }
}

/// <summary>Per-franchise rollup row.</summary>
public class FranchiseReportRow
{
    [JsonPropertyName("storeId")] public string StoreId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("sales")] public decimal Sales { get; set; }
    [JsonPropertyName("purchase")] public decimal Purchase { get; set; }
    [JsonPropertyName("outstanding")] public decimal Outstanding { get; set; }
    [JsonPropertyName("profit")] public decimal Profit { get; set; }
    [JsonPropertyName("marginPct")] public decimal MarginPct { get; set; }
}
