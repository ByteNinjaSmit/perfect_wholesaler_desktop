using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

/// <summary>POST staff/attendance/bulk. The server rejects JSON null for optional fields.</summary>
public sealed class AttendanceBulkRequest
{
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("onlyUnmarked")] public bool OnlyUnmarked { get; set; }

    /// <summary>Only these people; left out = everyone of the store filter.</summary>
    [JsonPropertyName("staffIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? StaffIds { get; set; }

    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }
}

/// <summary>POST staff/attendance/check-out-all.</summary>
public sealed class CheckOutAllRequest
{
    [JsonPropertyName("storeId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StoreId { get; set; }
}
