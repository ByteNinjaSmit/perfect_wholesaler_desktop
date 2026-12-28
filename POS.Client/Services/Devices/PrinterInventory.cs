using System.Printing;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Models.Devices;

namespace POS.Client.Services.Devices;

/// <summary>
/// Every printer installed for this Windows user, with its live state. Blocking spooler calls: run it
/// through <see cref="TimeLimitedProbe{T}"/>. Every queue and server handle is disposed.
/// </summary>
public sealed class PrinterInventory
{
    private static readonly EnumeratedPrintQueueTypes[] QueueTypes =
        { EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections };

    public IReadOnlyList<PrinterReport> Read()
    {
        var windowsDefault = PrintOutput.DefaultPrinterName();
        var installed = new List<PrinterReport>();
        using (var server = new LocalPrintServer())
        using (var queues = server.GetPrintQueues(QueueTypes))
        {
            foreach (var queue in queues)
                using (queue)
                    installed.Add(Describe(queue, windowsDefault));
        }

        var physical = installed
            .Where(p => p.Connection != DeviceMonitorConstants.Connections.Virtual)
            .Select(p => p.Name).OrderBy(n => n).ToList();
        var defaults = new PrintDefaults(PrintOutputSettings.PrinterName, PrintOutputSettings.A4PrinterName,
            PrintOutputSettings.AlwaysSavePdf, PrintOutputSettings.DirectPrint);
        var targets = PrinterReportRules.Targets(defaults, PrintOutputSettings.Documents, physical, windowsDefault,
            names => PrintOutput.ResolveA4Printer(defaults.A4PrinterName, defaults.PrinterName, names, windowsDefault));

        return PrinterReportRules.Arrange(installed, targets);
    }

    private static PrinterReport Describe(PrintQueue queue, string? windowsDefault)
    {
        var name = queue.Name;
        string? port = null;
        var state = DeviceMonitorConstants.PrinterStates.Attention;
        var stateText = DeviceMonitorConstants.PrinterStates.UnknownText;
        try
        {
            port = queue.QueuePort?.Name;
            var probe = PrinterStatusMonitor.ProbeQueue(queue);
            (state, stateText) = (PrinterReportRules.WireState(probe.State), probe.Label);
        }
        catch (Exception ex) when (ex is PrintSystemException or InvalidOperationException or ArgumentException)
        {
            // one broken driver must not hide the other printers
        }

        var isVirtual = PrintOutput.IsVirtualPrinter(name) || PrintOutput.IsVirtualPrinter(queue.FullName);
        return new PrinterReport
        {
            Name = name,
            Port = port,
            Connection = PrinterReportRules.Connection(name, port, isVirtual),
            State = state,
            StateText = stateText,
            IsDefault = string.Equals(name, windowsDefault, StringComparison.OrdinalIgnoreCase),
        };
    }
}
