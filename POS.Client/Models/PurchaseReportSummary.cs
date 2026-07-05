using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Aggregate figures for the Purchase List, returned by GET /purchases/summary.
/// Computed server-side over the SAME filter set as the list (date / store scope /
/// status / payment-status / supplier), so the header stats always agree with the
/// rows shown below.
/// </summary>
public class PurchaseReportSummary
{
    [JsonPropertyName("totalBills")]    public int     TotalBills    { get; set; }
    [JsonPropertyName("totalTaxable")]  public decimal TotalTaxable  { get; set; }
    [JsonPropertyName("totalGst")]      public decimal TotalGst      { get; set; }
    [JsonPropertyName("totalDiscount")] public decimal TotalDiscount { get; set; }
    [JsonPropertyName("grandTotal")]    public decimal GrandTotal    { get; set; }
    [JsonPropertyName("totalPaid")]     public decimal TotalPaid     { get; set; }
    [JsonPropertyName("totalDue")]      public decimal TotalDue      { get; set; }
}
