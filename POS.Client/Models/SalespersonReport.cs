using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>One salesperson row in GET /reports/salesperson/summary.</summary>
public class SalespersonRow
{
    [JsonPropertyName("salespersonId")] public string SalespersonId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("invoiceCount")] public int InvoiceCount { get; set; }
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("grossSales")] public decimal GrossSales { get; set; }
    [JsonPropertyName("returns")] public decimal Returns { get; set; }
    [JsonPropertyName("netSales")] public decimal NetSales { get; set; }
    [JsonPropertyName("avgBill")] public decimal AvgBill { get; set; }
}

/// <summary>Grand totals across all salespersons for the selected range / scope.</summary>
public class SalespersonTotals
{
    [JsonPropertyName("invoiceCount")] public int InvoiceCount { get; set; }
    [JsonPropertyName("totalQty")] public decimal TotalQty { get; set; }
    [JsonPropertyName("grossSales")] public decimal GrossSales { get; set; }
    [JsonPropertyName("returns")] public decimal Returns { get; set; }
    [JsonPropertyName("netSales")] public decimal NetSales { get; set; }
}

/// <summary>Payload of GET /reports/salesperson/summary (inside the ApiResponse envelope).</summary>
public class SalespersonSummary
{
    [JsonPropertyName("rows")] public List<SalespersonRow> Rows { get; set; } = new();
    [JsonPropertyName("totals")] public SalespersonTotals Totals { get; set; } = new();
}
