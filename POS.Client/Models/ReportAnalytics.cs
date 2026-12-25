using System.Text.Json.Serialization;
using POS.Client.Helpers;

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

    // Additive (Branch Accounts figures of the same franchise; absent on older servers).
    [JsonPropertyName("purchaseTaxable")] public decimal PurchaseTaxable { get; set; }
    [JsonPropertyName("received")] public decimal Received { get; set; }
    [JsonPropertyName("bills")] public int Bills { get; set; }

    [JsonPropertyName("lastBillDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastBillDate { get; set; }

    [JsonPropertyName("lastPaymentDate")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastPaymentDate { get; set; }

    [JsonPropertyName("byAccount")] public List<FranchiseAccountReceipt> ByAccount { get; set; } = new();
}

/// <summary>
/// One franchise of the Franchise Report as an accounts-panel row. It IS a <see cref="FranchiseBranchAccount"/>
/// (same store id / name, Sales = billed by the warehouse, Received, Outstanding, Bills, last dates, by-account), so
/// the statement window, the receive dialog and the payments pane work on it unchanged; retail sales / profit /
/// margin are the report's own columns.
/// </summary>
public class FranchiseAnalyticsRow : FranchiseBranchAccount
{
    /// <summary>Retail sales of the franchise store (net of returns).</summary>
    public decimal RetailSales { get; set; }
    public decimal Profit { get; set; }
    public decimal MarginPct { get; set; }
    public decimal PurchaseTaxable { get; set; }

    /// <summary>The analytics report is bills only: Receive shows only while something is outstanding.</summary>
    public override bool CanReceiveRow => HasOutstanding;

    public static FranchiseAnalyticsRow From(FranchiseReportRow r)
    {
        var row = new FranchiseAnalyticsRow
        {
            StoreId = r.StoreId, StoreName = r.Name,
            Bills = r.Bills, Sales = r.Purchase, Received = r.Received, Outstanding = r.Outstanding,
            LastBillDate = r.LastBillDate, LastPaymentDate = r.LastPaymentDate, ByAccount = r.ByAccount,
            RetailSales = r.Sales, Profit = r.Profit, MarginPct = r.MarginPct, PurchaseTaxable = r.PurchaseTaxable,
        };
        row.ApplyShares();
        return row;
    }
}
