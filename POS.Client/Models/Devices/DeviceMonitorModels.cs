using System.Text.Json.Serialization;

namespace POS.Client.Models.Devices;

// What the super admin reads back (GET /devices, GET /devices/:id).

public sealed record DeviceSummary
{
    public int Installed { get; init; }
    public int Active { get; init; }
    public int Inactive { get; init; }
    public int PrinterProblems { get; init; }
    public int Outdated { get; init; }
    public string? LatestVersion { get; init; }
}

public sealed record DeviceUser
{
    public string? Name { get; init; }
    public string? Username { get; init; }
    public string? Role { get; init; }
}

public sealed record PeripheralInfo : PeripheralReport
{
    public bool Connected { get; init; }
    public DateTime? LastConnectedAt { get; init; }
}

public sealed record DeviceInfo
{
    [JsonPropertyName("_id")]
    public string Id { get; init; } = string.Empty;
    public string? Label { get; init; }
    public string? MachineName { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? StatusText { get; init; }
    public DateTime? LastSeenAt { get; init; }
    public DateTime? FirstSeenAt { get; init; }
    public DeviceUser? User { get; init; }
    public DateTime? SignedInAt { get; init; }
    public string? StoreName { get; init; }
    public string? LocalIp { get; init; }
    public string? PublicIp { get; init; }
    public OsInfo? Os { get; init; }
    public string? WindowsUser { get; init; }
    public string? AppVersion { get; init; }
    public bool Outdated { get; init; }
    public DateTime? StartedAt { get; init; }
    public long? LatencyMs { get; init; }
    public SystemDetails? System { get; init; }
    public List<PrinterReport> Printers { get; init; } = new();
    public List<PeripheralInfo> Peripherals { get; init; } = new();
    public List<string> Problems { get; init; } = new();
}

public sealed record DeviceList
{
    public DeviceSummary Summary { get; init; } = new();
    public List<DeviceInfo> Devices { get; init; } = new();
}

public sealed record DeviceEvent
{
    public DateTime At { get; init; }
    public string? Type { get; init; }
    public string? Text { get; init; }
}

public sealed record DeviceDetail
{
    public DeviceInfo Device { get; init; } = new();
    public List<DeviceEvent> Events { get; init; } = new();
}
