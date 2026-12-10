using System.Text.RegularExpressions;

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
/// <param name="NoDialog">Bills and report previews: the Windows dialog must never appear.</param>
/// <param name="Silent">Slip / test print: print without a dialog when the target is ready and DirectPrint is on.</param>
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
    public const string NoA4Printer = "The bill printer is a thermal printer and no A4 printer is connected";

    /// <summary>Media narrower than this is a receipt / label roll, not a sheet an A4 bill can print on.</summary>
    private const double MinSheetWidthMm = 150;

    /// <summary>Receipt / label printer names: XP-80, POS-58, "80mm", Epson TM-T, TVS RP-3160 ...</summary>
    private static readonly Regex ThermalName = new(
        @"thermal|receipt|label|xprinter|(?<![a-z])pos(?![a-z])|(?<!\d)(58|76|80)\s?mm|(?<![a-z])xp[- ]?(58|76|80)(?!\d)|(?<![a-z])tm-[tu]\d|(?<![a-z])rp[- ]?\d{2,4}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>True for a receipt / label printer, judged by its name or the width of its default paper.</summary>
    public static bool IsThermal(string? printerName, double? mediaWidthMm = null)
        => (!string.IsNullOrWhiteSpace(printerName) && ThermalName.IsMatch(printerName))
           || mediaWidthMm is > 0 and < MinSheetWidthMm;

    /// <summary>
    /// Printer for an A4 document. A chosen A4 printer always wins. Otherwise the bill printer (blank = Windows
    /// default) - unless that is thermal, then a connected non-thermal printer, the Windows default first.
    /// </summary>
    /// <param name="physicalPrinters">Installed non-virtual printers.</param>
    /// <returns>Printer name, blank for "Windows default", or null when no printer can take an A4 sheet.</returns>
    public static string? ResolveA4Printer(string? a4Printer, string? billPrinter, IReadOnlyList<string> physicalPrinters,
        string? windowsDefault, Func<string, bool> isThermal, Func<string, bool> isReady)
    {
        if (!string.IsNullOrWhiteSpace(a4Printer)) return a4Printer.Trim();
        var bill = billPrinter?.Trim() ?? string.Empty;
        var effective = bill.Length > 0 ? bill : windowsDefault;
        if (string.IsNullOrWhiteSpace(effective) || !isThermal(effective)) return bill;

        return physicalPrinters
            .OrderByDescending(p => string.Equals(p, windowsDefault, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(p => !isThermal(p) && isReady(p));
    }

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
            : new PrintRouteDecision(PrintRoute.Dialog, target);   // pre-selected in the dialog
    }
}
