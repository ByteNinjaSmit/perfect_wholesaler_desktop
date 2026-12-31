using System.Text.Json.Serialization;
using POS.Client.Helpers;
using POS.Client.Services.Export;

namespace POS.Client.Models;

/// <summary>What both product-wise lists show about a product. An older server sends only the id and the name.</summary>
public abstract class ProductReportRow
{
    protected const string Unknown = "-";

    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("code")] public string? Code { get; set; }
    [JsonPropertyName("barcode")] public string? Barcode { get; set; }
    [JsonPropertyName("mrp")] public decimal? Mrp { get; set; }

    /// <summary>Share of the listed amount in percent; worked out here when the server does not send it.</summary>
    [JsonPropertyName("sharePct")] public decimal? SharePct { get; set; }

    /// <summary>The amount the share is a share of.</summary>
    [JsonIgnore] public abstract decimal Amount { get; }

    [JsonIgnore] public string CodeText => string.IsNullOrWhiteSpace(Code) ? Unknown : Code;
    [JsonIgnore] public string BarcodeText => Barcode ?? string.Empty;
    [JsonIgnore] public string MrpText => Mrp is > 0 ? Figure.Money(Mrp.Value) : Unknown;
    [JsonIgnore] public string ShareText => $"{Figure.Number(SharePct ?? 0, 1)}%";
    [JsonIgnore] public double ShareBar => (double)Math.Clamp(SharePct ?? 0, 0, 100);

    public bool Matches(string term) =>
        Name.Contains(term, StringComparison.OrdinalIgnoreCase)
        || (Code?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || (Barcode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);
}

/// <summary>Per-product sales summary row (net of GST, net of returns).</summary>
public class ProductSalesRow : ProductReportRow
{
    [JsonPropertyName("qtySold")] public decimal QtySold { get; set; }
    [JsonPropertyName("revenue")] public decimal Revenue { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }
    [JsonPropertyName("profit")] public decimal Profit { get; set; }
    [JsonPropertyName("avgSellingPrice")] public decimal AvgSellingPrice { get; set; }
    [JsonPropertyName("avgMarginPct")] public decimal AvgMarginPct { get; set; }
    [JsonPropertyName("returnedQty")] public decimal? ReturnedQty { get; set; }
    [JsonPropertyName("billCount")] public int? BillCount { get; set; }

    [JsonPropertyName("lastSoldAt")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? LastSoldAt { get; set; }

    [JsonIgnore] public override decimal Amount => Revenue;
    [JsonIgnore] public bool IsLoss => Profit < 0;
    [JsonIgnore] public string QtyText => Figure.Quantity(QtySold);
    [JsonIgnore] public string ReturnedText => ReturnedQty is > 0 ? Figure.Quantity(ReturnedQty.Value) : Unknown;
    [JsonIgnore] public string RevenueText => Figure.Money(Revenue);
    [JsonIgnore] public string CostText => Figure.Money(Cost);
    [JsonIgnore] public string ProfitText => Figure.Money(Profit);
    [JsonIgnore] public string AvgPriceText => Figure.Money(AvgSellingPrice);
    [JsonIgnore] public string MarginText => Figure.Number(AvgMarginPct, 1);
    [JsonIgnore] public string BillsText => BillCount?.ToString("N0", ExportFormatting.Indian) ?? Unknown;
}

/// <summary>Per-product purchase summary row.</summary>
public class ProductPurchaseRow : ProductReportRow
{
    [JsonPropertyName("qtyPurchased")] public decimal QtyPurchased { get; set; }
    [JsonPropertyName("purchaseAmount")] public decimal PurchaseAmount { get; set; }
    [JsonPropertyName("avgRate")] public decimal AvgRate { get; set; }
    [JsonPropertyName("billCount")] public int BillCount { get; set; }
    [JsonPropertyName("supplierCount")] public int SupplierCount { get; set; }

    /// <summary>purchase | opening | all (bills and opening stock).</summary>
    [JsonPropertyName("source")] public string? Source { get; set; }

    [JsonIgnore] public override decimal Amount => PurchaseAmount;
    [JsonIgnore] public string QtyText => Figure.Quantity(QtyPurchased);
    [JsonIgnore] public string AmountText => Figure.Money(PurchaseAmount);
    [JsonIgnore] public string RateText => Figure.Money(AvgRate);
    [JsonIgnore] public string SourceText => Source switch
    {
        ProductPurchaseSources.Opening => "Opening stock",
        ProductPurchaseSources.All => "Both",
        _ => "Purchases",
    };
}

public static class ProductPurchaseSources
{
    public const string Purchase = "purchase";
    public const string Opening = "opening";
    public const string All = "all";
}

/// <summary>GET /reports/product-purchase/summary: what was bought on bills and what came in as opening stock.</summary>
public class ProductPurchaseSummary
{
    [JsonPropertyName("purchaseQty")] public decimal PurchaseQty { get; set; }
    [JsonPropertyName("purchaseAmount")] public decimal PurchaseAmount { get; set; }
    [JsonPropertyName("openingQty")] public decimal OpeningQty { get; set; }
    [JsonPropertyName("openingAmount")] public decimal OpeningAmount { get; set; }
}

/// <summary>One product's figures, days and bills (GET /reports/product-sales|purchase/:productId).</summary>
public class ProductDetail
{
    [JsonPropertyName("product")] public ProductDetailProduct Product { get; set; } = new();
    [JsonPropertyName("totals")] public ProductDetailTotals Totals { get; set; } = new();
    [JsonPropertyName("byStore")] public List<ProductDetailGroup>? ByStore { get; set; }
    [JsonPropertyName("bySupplier")] public List<ProductDetailGroup>? BySupplier { get; set; }
    [JsonPropertyName("byDay")] public List<ProductDetailDay> ByDay { get; set; } = new();
    [JsonPropertyName("bills")] public List<ProductDetailBill> Bills { get; set; } = new();
}

public class ProductDetailProduct
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("code")] public string? Code { get; set; }
    [JsonPropertyName("barcode")] public string? Barcode { get; set; }
    [JsonPropertyName("mrp")] public decimal? Mrp { get; set; }
    [JsonPropertyName("unit")] public string? Unit { get; set; }
}

/// <summary>The sales figures or the purchase figures, whichever report asked.</summary>
public class ProductDetailTotals
{
    [JsonPropertyName("qtySold")] public decimal QtySold { get; set; }
    [JsonPropertyName("revenue")] public decimal Revenue { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }
    [JsonPropertyName("profit")] public decimal Profit { get; set; }
    [JsonPropertyName("avgSellingPrice")] public decimal AvgSellingPrice { get; set; }
    [JsonPropertyName("avgMarginPct")] public decimal AvgMarginPct { get; set; }
    [JsonPropertyName("returnedQty")] public decimal ReturnedQty { get; set; }
    [JsonPropertyName("qtyPurchased")] public decimal QtyPurchased { get; set; }
    [JsonPropertyName("purchaseAmount")] public decimal PurchaseAmount { get; set; }
    [JsonPropertyName("avgRate")] public decimal AvgRate { get; set; }
    [JsonPropertyName("billCount")] public int BillCount { get; set; }
    [JsonPropertyName("supplierCount")] public int SupplierCount { get; set; }
}

/// <summary>A store's or supplier's part of one product.</summary>
public class ProductDetailGroup
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }
    [JsonPropertyName("profit")] public decimal Profit { get; set; }
    [JsonPropertyName("billCount")] public int BillCount { get; set; }

    [JsonIgnore] public string QtyText => Figure.Quantity(Qty);
    [JsonIgnore] public string AmountText => Figure.Money(Amount);
    [JsonIgnore] public string ProfitText => Figure.Money(Profit);
    [JsonIgnore] public bool IsLoss => Profit < 0;
}

public class ProductDetailDay
{
    /// <summary>IST calendar day, yyyy-MM-dd.</summary>
    [JsonPropertyName("date")] public DateTime Date { get; set; }
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }

    /// <summary>Bar length, 0-100 of the best day; set by the view model.</summary>
    [JsonIgnore] public double Bar { get; set; }
    [JsonIgnore] public string DateText => ExportFormatting.FormatDate(Date);
    [JsonIgnore] public string QtyText => Figure.Quantity(Qty);
    [JsonIgnore] public string AmountText => Figure.Money(Amount);
}

public class ProductDetailBill
{
    public const string SaleSource = "sale";
    public const string PurchaseSource = "purchase";

    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;

    [JsonPropertyName("no")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string No { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    [JsonConverter(typeof(UtcToLocalNullableDateTimeConverter))]
    public DateTime? Date { get; set; }

    [JsonPropertyName("party")] public string Party { get; set; } = string.Empty;
    [JsonPropertyName("qty")] public decimal Qty { get; set; }
    [JsonPropertyName("rate")] public decimal Rate { get; set; }
    [JsonPropertyName("amount")] public decimal Amount { get; set; }

    /// <summary>sale | purchase | opening (an opening stock entry is not a bill).</summary>
    [JsonPropertyName("source")] public string? Source { get; set; }

    [JsonIgnore] public string DateText => Date is { } d ? ExportFormatting.FormatDate(d) : string.Empty;
    [JsonIgnore] public string QtyText => Figure.Quantity(Qty);
    [JsonIgnore] public string RateText => Figure.Money(Rate);
    [JsonIgnore] public string AmountText => Figure.Money(Amount);
}
