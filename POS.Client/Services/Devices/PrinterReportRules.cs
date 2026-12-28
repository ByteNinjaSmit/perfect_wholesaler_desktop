using System.Text.RegularExpressions;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>A printer name something is sent to, and what it is ("Bills", "A4" or a document name).</summary>
public sealed record PrinterUse(string PrinterName, string Use);

/// <summary>Pure rules that turn spooler facts into the reported printer list (no spooler calls here).</summary>
public static class PrinterReportRules
{
    private static readonly string[] VirtualPorts = { "PORTPROMPT:", "nul:", "FILE:", "SHRFAX:", "XPSPort:" };
    private static readonly string[] UsbPorts = { "USB", "DOT4" };
    private static readonly string[] NetworkPorts = { "IP_", "WSD", "http", "TCP", @"\\" };
    private static readonly Regex Ipv4 = new(@"(?<!\d)(\d{1,3}\.){3}\d{1,3}(?!\d)", RegexOptions.Compiled);

    public static string Connection(string name, string? port, bool isVirtual)
    {
        port ??= string.Empty;
        if (isVirtual || VirtualPorts.Contains(port, StringComparer.OrdinalIgnoreCase))
            return DeviceMonitorConstants.Connections.Virtual;
        if (StartsWithAny(port, UsbPorts)) return DeviceMonitorConstants.Connections.Usb;
        if (name.StartsWith(@"\\", StringComparison.Ordinal) || StartsWithAny(port, NetworkPorts) || Ipv4.IsMatch(port))
            return DeviceMonitorConstants.Connections.Network;
        return DeviceMonitorConstants.Connections.Other;
    }

    public static string WireState(PrinterState state) => state switch
    {
        PrinterState.Ready => DeviceMonitorConstants.PrinterStates.Ready,
        PrinterState.Printing => DeviceMonitorConstants.PrinterStates.Printing,
        PrinterState.PdfMode => DeviceMonitorConstants.PrinterStates.Pdf,
        PrinterState.Offline => DeviceMonitorConstants.PrinterStates.Offline,
        PrinterState.Disconnected => DeviceMonitorConstants.PrinterStates.Disconnected,
        PrinterState.PaperOut => DeviceMonitorConstants.PrinterStates.PaperOut,
        PrinterState.NotFound => DeviceMonitorConstants.PrinterStates.NotFound,
        _ => DeviceMonitorConstants.PrinterStates.Attention,
    };

    /// <summary>
    /// What Printer Settings sends where. "Bills" follows the chosen printer, else the Windows default;
    /// nothing is listed for output that is saved as PDF.
    /// </summary>
    /// <param name="resolveA4">(physical printers) => A4 target; blank = Windows default, null = none can take A4.</param>
    public static IReadOnlyList<PrinterUse> Targets(
        PrintDefaults defaults,
        IReadOnlyDictionary<string, DocPrintProfile> documents,
        IReadOnlyList<string> physical,
        string? windowsDefault,
        Func<IReadOnlyList<string>, string?> resolveA4)
    {
        var uses = new List<PrinterUse>();
        // The Windows default counts only when it is a real printer.
        var fallback = physical.FirstOrDefault(p => string.Equals(p, windowsDefault, StringComparison.OrdinalIgnoreCase));
        if (!defaults.AlwaysSavePdf)
        {
            var bills = string.IsNullOrWhiteSpace(defaults.PrinterName) ? fallback : defaults.PrinterName.Trim();
            if (bills != null) uses.Add(new PrinterUse(bills, DeviceMonitorConstants.Uses.Bills));

            var a4 = resolveA4(physical);
            if (a4 == string.Empty) a4 = fallback;
            if (a4 != null) uses.Add(new PrinterUse(a4, DeviceMonitorConstants.Uses.A4));
        }

        foreach (var entry in PrintDocCatalog.All)
        {
            if (!documents.TryGetValue(entry.Key, out var own) || string.IsNullOrWhiteSpace(own.PrinterName)) continue;
            var savesPdf = own.Output == PrintOutputModes.Pdf
                           || (defaults.AlwaysSavePdf && own.Output != PrintOutputModes.Print);
            if (!savesPdf) uses.Add(new PrinterUse(own.PrinterName.Trim(), entry.Label));
        }
        return uses;
    }

    /// <summary>
    /// Adds the uses to the installed printers, adds a "not found" line for a chosen printer that is gone,
    /// and orders the list so the printers in use survive the size limit.
    /// </summary>
    public static IReadOnlyList<PrinterReport> Arrange(IEnumerable<PrinterReport> installed, IReadOnlyList<PrinterUse> targets)
    {
        var byName = targets
            .GroupBy(t => t.PrinterName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(t => t.Use).Distinct().ToList(),
                StringComparer.OrdinalIgnoreCase);

        var printers = installed
            .Select(p => byName.Remove(p.Name, out var uses) ? p with { Uses = uses } : p)
            .ToList();

        printers.AddRange(byName.Select(missing => new PrinterReport
        {
            Name = missing.Key,
            Connection = DeviceMonitorConstants.Connections.Other,
            State = DeviceMonitorConstants.PrinterStates.NotFound,
            StateText = DeviceMonitorConstants.PrinterStates.NotFoundText,
            Uses = missing.Value,
        }));

        return printers
            .OrderByDescending(p => p.Uses.Count > 0)
            .ThenByDescending(p => p.IsDefault)
            .ThenBy(p => p.Connection == DeviceMonitorConstants.Connections.Virtual)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool StartsWithAny(string value, IEnumerable<string> prefixes) =>
        prefixes.Any(p => value.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}
