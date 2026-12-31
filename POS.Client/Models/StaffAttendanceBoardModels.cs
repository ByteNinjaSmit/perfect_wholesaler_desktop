using System.Text.Json.Serialization;

namespace POS.Client.Models;

/// <summary>Staff line of the month register (GET staff/attendance/register).</summary>
public sealed class RegisterStaff
{
    [JsonPropertyName("_id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("staffCode")] public string StaffCode { get; set; } = string.Empty;
    [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
    [JsonPropertyName("storeName")] public string? StoreName { get; set; }
    [JsonPropertyName("joiningDate")] public string? JoiningDate { get; set; }
    [JsonPropertyName("exitDate")] public string? ExitDate { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = Constants.StaffEnums.StaffActive;
}

public sealed class RegisterRow
{
    [JsonPropertyName("staff")] public RegisterStaff Staff { get; set; } = new();
    /// <summary>"yyyy-MM-dd" → "present" / "absent"; a day without a record is not listed.</summary>
    [JsonPropertyName("marks")] public Dictionary<string, string> Marks { get; set; } = new();
    [JsonPropertyName("present")] public int Present { get; set; }
    [JsonPropertyName("absent")] public int Absent { get; set; }
}

public sealed class AttendanceRegister
{
    [JsonPropertyName("month")] public string? Month { get; set; }
    [JsonPropertyName("today")] public string? Today { get; set; }
    [JsonPropertyName("rows")] public List<RegisterRow> Rows { get; set; } = new();
}

/// <summary>Outcome of a bulk mark or "check out all".</summary>
public sealed class AttendanceBulkResult
{
    [JsonPropertyName("changed")] public int Changed { get; set; }
    [JsonPropertyName("skipped")] public int Skipped { get; set; }
    [JsonPropertyName("failed")] public List<AttendanceBulkFailure> Failed { get; set; } = new();
}

public sealed class AttendanceBulkFailure
{
    [JsonPropertyName("staffId")] public string StaffId { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;
}
