using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>One product at or below its reorder threshold in GET /reports/inventory/reorder.</summary>
public class ReorderAlertRow
{
    [JsonPropertyName("productId")] public string ProductId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("barcode")] public string Barcode { get; set; } = string.Empty;
    [JsonPropertyName("currentQty")] public decimal CurrentQty { get; set; }
    [JsonPropertyName("reorderLevel")] public decimal ReorderLevel { get; set; }
    [JsonPropertyName("effectiveThreshold")] public decimal EffectiveThreshold { get; set; }
    [JsonPropertyName("shortfall")] public decimal Shortfall { get; set; }
}

/// <summary>Header totals of the reorder report.</summary>
public class ReorderAlertTotals
{
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("totalShortfallQty")] public decimal TotalShortfallQty { get; set; }
}

/// <summary>Payload of GET /reports/inventory/reorder (inside the ApiResponse envelope).</summary>
public class ReorderAlertSummary
{
    [JsonPropertyName("rows")] public List<ReorderAlertRow> Rows { get; set; } = new();
    [JsonPropertyName("totals")] public ReorderAlertTotals Totals { get; set; } = new();
}
