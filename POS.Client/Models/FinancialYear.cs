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
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime StartDate { get; set; }

    [JsonPropertyName("endDate")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalDateTimeConverter))] public DateTime EndDate { get; set; }

    // 'active' | 'closed'
    [JsonPropertyName("status")]
    public string Status { get; set; } = "active";

    [JsonPropertyName("isCurrent")]
    public bool IsCurrent { get; set; }

    [JsonPropertyName("closedAt")]
    [System.Text.Json.Serialization.JsonConverter(typeof(POS.Client.Helpers.UtcToLocalNullableDateTimeConverter))] public DateTime? ClosedAt { get; set; }

    [JsonIgnore]
    public bool IsClosed => string.Equals(Status, "closed", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public string StatusLabel => IsClosed ? "Closed" : (IsCurrent ? "Active (Current)" : "Active");

    // The server stores IST midnight as UTC (31-Mar 18:30Z for 1-Apr). Converting through the PC
    // zone made a non-IST PC show 31-Mar, so the FY boundaries are resolved on the IST calendar.
    [JsonIgnore]
    public DateTime StartDay => ToIstDay(StartDate);

    [JsonIgnore]
    public DateTime EndDay => ToIstDay(EndDate);

    [JsonIgnore]
    public string PeriodLabel => $"{StartDay:dd-MMM-yyyy} → {EndDay:dd-MMM-yyyy}";

    private static DateTime ToIstDay(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Unspecified ? value : value.ToUniversalTime();
        return value.Kind == DateTimeKind.Unspecified
            ? value.Date
            : TimeZoneInfo.ConvertTimeFromUtc(utc, POS.Client.Helpers.CashSessionPolicy.IndiaTimeZone()).Date;
    }
}
