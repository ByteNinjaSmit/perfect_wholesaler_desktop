using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Aggregate figures for the Sales List, returned by GET /sales/summary. Computed
/// server-side over the SAME filter set as the list (date / store scope / status /
/// bill type / payment / payment-status), so the header stats always agree with the
/// rows shown below.
/// </summary>
public class SalesReportSummary
{
    [JsonPropertyName("totalBills")]   public int     TotalBills   { get; set; }
    [JsonPropertyName("totalRevenue")] public decimal TotalRevenue { get; set; }
    [JsonPropertyName("totalPaid")]    public decimal TotalPaid    { get; set; }
    [JsonPropertyName("totalUnpaid")]  public decimal TotalUnpaid  { get; set; }
    [JsonPropertyName("cash")]         public decimal Cash         { get; set; }
    [JsonPropertyName("upi")]          public decimal Upi          { get; set; }
    [JsonPropertyName("credit")]       public decimal Credit       { get; set; }
}
