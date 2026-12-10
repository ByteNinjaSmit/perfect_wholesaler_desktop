namespace POS.Client.Helpers;

/// <summary>Where a print job goes.</summary>
public enum PrintRoute
{
    /// <summary>Straight to the named physical printer, no window.</summary>
    Printer,
    /// <summary>Saved as a PDF in the configured PDF folder.</summary>
    Pdf,
    /// <summary>The Windows print dialog (only ever chosen for jobs that are allowed to show it).</summary>
    Dialog,
}

/// <summary>Everything the routing decision needs; no WPF / spooler types so it is unit-testable.</summary>
/// <param name="AlwaysSavePdf">Printer Settings: always save PDFs.</param>
/// <param name="NoDialog">Report preview: the Windows dialog must never appear.</param>
/// <param name="Silent">Counter bill: print without a dialog when the target is ready and DirectPrint is on.</param>
/// <param name="DirectPrint">Printer Settings: print straight to the printer.</param>
/// <param name="ConfiguredPrinter">Printer chosen in Printer Settings for this paper size (blank = Windows default).</param>
/// <param name="PhysicalPrinters">Installed non-virtual printers.</param>
/// <param name="WindowsDefaultPrinter">Windows default printer name (may be virtual / null).</param>
/// <param name="IsReady">True when the named printer is connected and able to print.</param>
public sealed record PrintRouteInput(
    bool AlwaysSavePdf,
    bool NoDialog,
    bool Silent,
    bool DirectPrint,
    string? ConfiguredPrinter,
    IReadOnlyList<string> PhysicalPrinters,
    string? WindowsDefaultPrinter,
    Func<string, bool> IsReady);

/// <param name="Reason">Why the job did not go to a printer (shown to the user with the PDF path); null for Printer / Dialog.</param>
public sealed record PrintRouteDecision(PrintRoute Route, string? PrinterName = null, string? Reason = null);

/// <summary>
/// Pure routing rule for <see cref="PrintOutput.Print"/>. A job that must never show the Windows dialog
/// (<see cref="PrintRouteInput.NoDialog"/>) ends in exactly one of: the configured / default physical printer,
/// or a PDF - including when the configured printer was removed or is not connected.
/// </summary>
public static class PrintRouter
{
    public const string NoPrinterInstalled = "No printer is installed";

    public static PrintRouteDecision Decide(PrintRouteInput i)
    {
        if (i.AlwaysSavePdf) return new PrintRouteDecision(PrintRoute.Pdf, null, "Printer Settings is set to always save PDFs");
        if (i.PhysicalPrinters.Count == 0) return new PrintRouteDecision(PrintRoute.Pdf, null, NoPrinterInstalled);

        string? target = null;
        string? missing = null;
        if (!string.IsNullOrWhiteSpace(i.ConfiguredPrinter))
        {
            target = i.PhysicalPrinters.FirstOrDefault(p => string.Equals(p, i.ConfiguredPrinter.Trim(), StringComparison.OrdinalIgnoreCase));
            if (target == null) missing = $"Printer \"{i.ConfiguredPrinter.Trim()}\" is not installed";
        }
        else
        {
            target = i.PhysicalPrinters.FirstOrDefault(p => string.Equals(p, i.WindowsDefaultPrinter, StringComparison.OrdinalIgnoreCase));
            if (target == null) missing = "No usable default printer is set";
        }

        if (target == null)
            return i.NoDialog ? new PrintRouteDecision(PrintRoute.Pdf, null, missing) : new PrintRouteDecision(PrintRoute.Dialog);

        bool ready = i.IsReady(target);
        if (i.NoDialog)
            return ready
                ? new PrintRouteDecision(PrintRoute.Printer, target)
                : new PrintRouteDecision(PrintRoute.Pdf, null, $"Printer \"{target}\" is not connected");

        return i.Silent && i.DirectPrint && ready
            ? new PrintRouteDecision(PrintRoute.Printer, target)
            : new PrintRouteDecision(PrintRoute.Dialog);
    }
}
