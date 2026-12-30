using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Batch-cost based profit figures returned by /reports/profit/*.
/// All values are net of GST and net of sale returns:
///   profit = revenue (taxable, after discount, before GST) − historical batch cost.
/// </summary>
public class ProfitFigure
{
    [JsonPropertyName("revenue")] public decimal Revenue { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }
    [JsonPropertyName("profit")] public decimal Profit { get; set; }
    [JsonPropertyName("marginPct")] public decimal MarginPct { get; set; }

    /// <summary>Total of several locations; the margin is worked out on the totals, as the server does.</summary>
    public static ProfitFigure Sum(IEnumerable<ProfitFigure> figures)
    {
        var list = figures.ToList();
        var revenue = list.Sum(f => f.Revenue);
        var cost = list.Sum(f => f.Cost);
        var profit = revenue - cost;
        return new ProfitFigure
        {
            Revenue = revenue,
            Cost = cost,
            Profit = profit,
            MarginPct = revenue > 0 ? Math.Round(profit / revenue * 100, 2, MidpointRounding.AwayFromZero) : 0,
        };
    }
}

/// <summary>Warehouse block — direct wholesale/online margin + the warehouse side of franchise sales.</summary>
public class WarehouseProfit : ProfitFigure
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("fromDirectSales")] public ProfitFigure? FromDirectSales { get; set; }
    [JsonPropertyName("fromFranchiseSales")] public ProfitFigure? FromFranchiseSales { get; set; }
}

/// <summary>One store's retail margin (cost = transfer cost or franchise wholesale cost).</summary>
public class StoreProfit : ProfitFigure
{
    [JsonPropertyName("storeId")] public string StoreId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
}

public class ProfitRange
{
    [JsonPropertyName("from")] public string? From { get; set; }
    [JsonPropertyName("to")] public string? To { get; set; }
}

/// <summary>Scoped profit summary. Warehouse + Company are null for store-scoped users.</summary>
public class ProfitSummary
{
    [JsonPropertyName("range")] public ProfitRange? Range { get; set; }
    [JsonPropertyName("company")] public ProfitFigure? Company { get; set; }
    [JsonPropertyName("warehouse")] public WarehouseProfit? Warehouse { get; set; }
    [JsonPropertyName("stores")] public List<StoreProfit> Stores { get; set; } = new();
}

/// <summary>One row of the per-product profit drilldown.</summary>
public class ProfitProductRow
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("qtySold")] public decimal QtySold { get; set; }
    [JsonPropertyName("revenue")] public decimal Revenue { get; set; }
    [JsonPropertyName("cost")] public decimal Cost { get; set; }
    [JsonPropertyName("profit")] public decimal Profit { get; set; }
    [JsonPropertyName("marginPct")] public decimal MarginPct { get; set; }
    [JsonIgnore] public bool IsLoss => Profit < 0;
}

/// <summary>
/// Flattened display card for the summary strip (built in the view model so the
/// company / warehouse / per-store cards all render through one template).
/// </summary>
public class ProfitCardItem
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public decimal Cost { get; set; }
    public decimal Profit { get; set; }
    public decimal MarginPct { get; set; }
    /// <summary>True for the Company Total card (exported; on screen its figures are the top row).</summary>
    public bool IsTotal { get; set; }

    public bool IsLoss => Profit < 0;
    public string ProfitLabel => IsLoss ? "Loss" : "Profit";
    /// <summary>Shown under <see cref="ProfitLabel"/>, which carries the sign.</summary>
    public decimal ProfitAmount => Math.Abs(Profit);
}
