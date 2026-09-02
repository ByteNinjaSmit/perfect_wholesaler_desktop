using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>
/// Financial year (GET /financial-years). Read-only — the server rolls the FY
/// over automatically on 1 April (Indian calendar).
/// </summary>
public class FinancialYear
{
    [JsonPropertyName("_id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("startDate")]
    public DateTime StartDate { get; set; }

    [JsonPropertyName("endDate")]
    public DateTime EndDate { get; set; }

    // 'active' | 'closed'
    [JsonPropertyName("status")]
    public string Status { get; set; } = "active";

    [JsonPropertyName("isCurrent")]
    public bool IsCurrent { get; set; }

    [JsonPropertyName("closedAt")]
    public DateTime? ClosedAt { get; set; }

    [JsonIgnore]
    public bool IsClosed => string.Equals(Status, "closed", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public string StatusLabel => IsClosed ? "Closed" : (IsCurrent ? "Active (Current)" : "Active");

    [JsonIgnore]
    public string PeriodLabel => $"{StartDate:dd-MMM-yyyy} → {EndDate:dd-MMM-yyyy}";
}
