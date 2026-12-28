namespace POS.Client.Models.Devices;

// What this computer sends (POST /devices/heartbeat). Null values are left out of the request.

public sealed record OsInfo
{
    public string? Name { get; init; }
    public string? Version { get; init; }
    public string? Arch { get; init; }
}

public sealed record SystemDetails
{
    public long? RamTotalMb { get; init; }
    public long? RamFreeMb { get; init; }
    public long? DiskTotalGb { get; init; }
    public long? DiskFreeGb { get; init; }
    public string? Screen { get; init; }
}

public sealed record PrinterReport
{
    public string Name { get; init; } = string.Empty;
    public string? Port { get; init; }
    public string Connection { get; init; } = string.Empty;
    public string State { get; init; } = string.Empty;
    public string? StateText { get; init; }
    public bool IsDefault { get; init; }
    public IReadOnlyList<string> Uses { get; init; } = Array.Empty<string>();
}

public record PeripheralReport
{
    public string Key { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
}

/// <summary>Whatever is left out means "unchanged": signed_out / closing carry only the id and the event.</summary>
public sealed record HeartbeatRequest
{
    public string DeviceId { get; init; } = string.Empty;
    public string Event { get; init; } = string.Empty;
    public string? MachineName { get; init; }
    public string? WindowsUser { get; init; }
    public OsInfo? Os { get; init; }
    public string? AppVersion { get; init; }
    public string? LocalIp { get; init; }
    public DateTime? StartedAt { get; init; }
    public long? LatencyMs { get; init; }
    public SystemDetails? System { get; init; }
    /// <summary>Null (left out) = unchanged; an empty list = none.</summary>
    public IReadOnlyList<PrinterReport>? Printers { get; init; }
    public IReadOnlyList<PeripheralReport>? Peripherals { get; init; }
}

public sealed record HeartbeatReply
{
    public int? NextInMs { get; init; }
}
