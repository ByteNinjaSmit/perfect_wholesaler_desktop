using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models.Devices;

namespace POS.Client.ViewModels.Devices;

/// <summary>Turns one computer's data into the lines of the detail panel (pure).</summary>
public static class DeviceDetailBuilder
{
    private const string Unknown = "—";
    private const double MbPerGb = 1024;

    public static bool IsActive(DeviceInfo d) => d.Status == DeviceMonitorConstants.Statuses.Active;

    public static string When(DateTime? at) =>
        at is { } value ? IstDateTime.Format(value, "dd-MMM-yyyy hh:mm tt") : Unknown;

    /// <summary>"2 min ago" for a list; the exact time goes in the tooltip.</summary>
    public static string Ago(DateTime? at, DateTime utcNow)
    {
        if (at is not { } value) return Unknown;
        var past = utcNow - value.ToUniversalTime();
        if (past < TimeSpan.FromMinutes(1)) return "just now";
        if (past < TimeSpan.FromHours(1)) return $"{(int)past.TotalMinutes} min ago";
        if (past < TimeSpan.FromDays(1)) return $"{(int)past.TotalHours} h ago";
        return $"{(int)past.TotalDays} d ago";
    }

    /// <summary>The printer bills go to, else the Windows default, else any real printer.</summary>
    public static PrinterReport? BillPrinter(DeviceInfo d) =>
        d.Printers.FirstOrDefault(p => p.Uses.Contains(DeviceMonitorConstants.Uses.Bills))
        ?? d.Printers.FirstOrDefault(p => p.IsDefault)
        ?? d.Printers.FirstOrDefault(p => p.Connection != DeviceMonitorConstants.Connections.Virtual);

    /// <summary>Same rule as the server's "printer problems" count: a printer in use or the default cannot print.</summary>
    public static bool HasPrinterTrouble(DeviceInfo d) => IsActive(d) && d.Printers.Any(p =>
        p.Connection != DeviceMonitorConstants.Connections.Virtual
        && DeviceMonitorConstants.PrinterStates.Problems.Contains(p.State)
        && (p.IsDefault || p.Uses.Count > 0));

    public static string PrinterColor(string state) => state switch
    {
        DeviceMonitorConstants.PrinterStates.Ready or DeviceMonitorConstants.PrinterStates.Printing => MonitorColors.Green,
        DeviceMonitorConstants.PrinterStates.Pdf => MonitorColors.Blue,
        DeviceMonitorConstants.PrinterStates.PaperOut or DeviceMonitorConstants.PrinterStates.Attention => MonitorColors.Amber,
        _ => MonitorColors.Red,
    };

    /// <summary>App, server, printer and scanner at a glance. An inactive computer has nothing live: grey.</summary>
    public static IReadOnlyList<ChipLine> Chips(DeviceInfo d)
    {
        var active = IsActive(d);
        var app = d.Status switch
        {
            DeviceMonitorConstants.Statuses.Active => new ChipLine("App", "Running", MonitorColors.Green),
            DeviceMonitorConstants.Statuses.SignedOut => new ChipLine("App", "Signed out", MonitorColors.Grey),
            DeviceMonitorConstants.Statuses.Closed => new ChipLine("App", "Closed", MonitorColors.Grey),
            _ => new ChipLine("App", "No signal", MonitorColors.Red),
        };

        var server = d.LatencyMs is { } ms
            ? new ChipLine("Server", ms > DeviceMonitorConstants.SlowLatencyMs ? $"Slow {ms} ms" : $"{ms} ms",
                ms > DeviceMonitorConstants.SlowLatencyMs ? MonitorColors.Amber : MonitorColors.Green)
            : new ChipLine("Server", "Not measured", MonitorColors.Grey);

        var bill = BillPrinter(d);
        var printer = bill == null
            ? new ChipLine("Printer", "None", MonitorColors.Grey)
            : new ChipLine("Printer", bill.StateText ?? bill.State, PrinterColor(bill.State));

        var scanners = d.Peripherals.Where(p => p.Kind == DeviceMonitorConstants.Kinds.Scanner).ToList();
        var scanner = scanners.Count == 0 ? new ChipLine("Scanner", "Not detected", MonitorColors.Grey)
            : scanners.Any(p => p.Connected) ? new ChipLine("Scanner", "Connected", MonitorColors.Green)
            : new ChipLine("Scanner", "Disconnected", MonitorColors.Red);

        ChipLine Live(ChipLine chip) => active ? chip : chip with { Color = MonitorColors.Grey };
        return new[] { app, Live(server), Live(printer), Live(scanner) };
    }

    public static IReadOnlyList<InfoLine> Computer(DeviceInfo d)
    {
        var s = d.System;
        var lines = new List<InfoLine>
        {
            new("Machine", Or(d.MachineName)),
            new("Windows", Or($"{d.Os?.Name} {d.Os?.Arch}".Trim())),
            new("Windows version", Or(d.Os?.Version)),
            new("Windows user", Or(d.WindowsUser)),
            new("App version", d.Outdated ? $"{Or(d.AppVersion)} (old)" : Or(d.AppVersion)),
            new("Memory", Space(s?.RamFreeMb / MbPerGb, s?.RamTotalMb / MbPerGb)),
            new("System disk", Space(s?.DiskFreeGb, s?.DiskTotalGb)),
            new("Screen", Or(s?.Screen)),
            new("App started", When(d.StartedAt)),
            new("First seen", When(d.FirstSeenAt)),
        };
        return lines;
    }

    public static IReadOnlyList<InfoLine> Account(DeviceInfo d) => new List<InfoLine>
    {
        new("Name", Or(d.User?.Name)),
        new("Username", Or(d.User?.Username)),
        new("Role", Or(RoleName(d.User?.Role))),
        new("Store", Or(d.StoreName)),
        new("Signed in", When(d.SignedInAt)),
    };

    public static IReadOnlyList<InfoLine> Network(DeviceInfo d) => new List<InfoLine>
    {
        new("Local IP", Or(d.LocalIp), !string.IsNullOrWhiteSpace(d.LocalIp)),
        new("Public IP", Or(d.PublicIp), !string.IsNullOrWhiteSpace(d.PublicIp)),
        new("Server reply", d.LatencyMs is { } ms ? $"{ms} ms" : Unknown),
        new("Last seen", When(d.LastSeenAt)),
    };

    public static IReadOnlyList<PrinterLine> Printers(DeviceInfo d) => d.Printers.Select(p => new PrinterLine(
        p.Name,
        p.StateText ?? p.State,
        IsActive(d) ? PrinterColor(p.State) : MonitorColors.Grey,
        string.Join(" · ", new[] { p.Connection.ToUpperInvariant(), p.Port, p.IsDefault ? "Windows default" : null }
            .Where(x => !string.IsNullOrWhiteSpace(x))),
        p.Uses.Count == 0 ? string.Empty : "Used for: " + string.Join(", ", p.Uses))).ToList();

    public static IReadOnlyList<PeripheralLine> Peripherals(DeviceInfo d) => d.Peripherals.Select(p => new PeripheralLine(
        Icon(p.Kind),
        p.Name,
        char.ToUpperInvariant(p.Kind.FirstOrDefault('o')) + (p.Kind.Length > 1 ? p.Kind[1..] : "ther"),
        p.Connected ? "Connected" : $"Not connected · last {When(p.LastConnectedAt)}",
        p.Connected && IsActive(d) ? MonitorColors.Green : MonitorColors.Grey)).ToList();

    public static string Icon(string kind) => kind switch
    {
        DeviceMonitorConstants.Kinds.Scanner => "▥",
        DeviceMonitorConstants.Kinds.Keyboard => "⌨",
        DeviceMonitorConstants.Kinds.Mouse => "🖱",
        DeviceMonitorConstants.Kinds.Camera => "📷",
        DeviceMonitorConstants.Kinds.Storage => "💾",
        DeviceMonitorConstants.Kinds.Serial => "⚖",
        DeviceMonitorConstants.Kinds.Audio => "🔊",
        DeviceMonitorConstants.Kinds.Network => "🌐",
        DeviceMonitorConstants.Kinds.Display => "🖥",
        _ => "🔌",
    };

    private static string? RoleName(string? role) => role?.Replace('_', ' ');

    private static string Or(string? value) => string.IsNullOrWhiteSpace(value) ? Unknown : value;

    private static string Space(double? free, double? total) =>
        total is { } t ? $"{free ?? 0:0.#} GB free of {t:0.#} GB" : Unknown;
}
