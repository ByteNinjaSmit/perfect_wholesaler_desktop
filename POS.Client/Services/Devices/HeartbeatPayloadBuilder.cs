using System.Diagnostics;
using POS.Client.Constants;
using POS.Client.Models.Devices;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Devices;

/// <summary>Puts one heartbeat together and keeps it within the server's limits.</summary>
public sealed class HeartbeatPayloadBuilder : IHeartbeatPayloadSource
{
    private readonly DeviceIdentity _identity;
    private readonly ISystemInfoReader _system;
    private readonly IConnectivityService _connectivity;
    private readonly IUpdateService _updates;
    private readonly Func<string> _readLocalIp;
    /// <summary>Same value for the whole run: the server detects restarts by it.</summary>
    private readonly DateTime _startedAt;

    public HeartbeatPayloadBuilder(DeviceIdentity identity, ISystemInfoReader system,
        IConnectivityService connectivity, IUpdateService updates, Func<string>? readLocalIp = null)
    {
        // The first heartbeat leaves before the navbar has measured anything.
        _readLocalIp = readLocalIp ?? ConnectivityService.GetLocalIPv4;
        _identity = identity;
        _system = system;
        _connectivity = connectivity;
        _updates = updates;
        using var process = Process.GetCurrentProcess();
        _startedAt = process.StartTime.ToUniversalTime();
    }

    public HeartbeatRequest BuildSignal(string eventName) => new()
    {
        DeviceId = _identity.DeviceId,
        Event = eventName,
    };

    public HeartbeatRequest BuildAlive(HardwareSnapshot hardware)
    {
        var network = _connectivity.Current;
        var os = _system.ReadOs();
        var system = _system.ReadSystem();
        return BuildSignal(DeviceMonitorConstants.Events.Alive) with
        {
            MachineName = Text(_identity.MachineName),
            WindowsUser = Text(Environment.UserName),
            Os = new OsInfo { Name = Text(os.Name), Version = Text(os.Version), Arch = Text(os.Arch) },
            AppVersion = Text(_updates.CurrentVersion),
            LocalIp = LocalIp(network.LocalIp) ?? LocalIp(_readLocalIp()),
            StartedAt = _startedAt,
            LatencyMs = network.ServerUp ? network.LatencyMs : null,
            System = system with { Screen = Text(system.Screen) },
            Printers = hardware.Printers?.Take(DeviceMonitorConstants.MaxPrinters).Select(Trim).ToList(),
            Peripherals = hardware.Peripherals?.Take(DeviceMonitorConstants.MaxPeripherals).Select(Trim).ToList(),
        };
    }

    /// <summary>Trimmed and cut to the limit; null (left out of the request) when there is nothing.</summary>
    public static string? Text(string? value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        return value.Length <= DeviceMonitorConstants.MaxTextLength ? value : value[..DeviceMonitorConstants.MaxTextLength];
    }

    // The navbar shows "—" until it has an address.
    private static string? LocalIp(string? ip) => System.Net.IPAddress.TryParse(ip, out _) ? ip : null;

    private static PrinterReport Trim(PrinterReport printer) => printer with
    {
        Name = Text(printer.Name) ?? string.Empty,
        Port = Text(printer.Port),
        StateText = Text(printer.StateText),
        Uses = printer.Uses.Select(Text).OfType<string>().Take(DeviceMonitorConstants.MaxPrinters).ToList(),
    };

    private static PeripheralReport Trim(PeripheralReport device) => device with
    {
        Key = Text(device.Key) ?? string.Empty,
        Name = Text(device.Name) ?? string.Empty,
    };
}
