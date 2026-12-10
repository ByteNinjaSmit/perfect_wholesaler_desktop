using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Printing;

public class PrintRouterTests
{
    private static readonly string[] Printers = { "Xprinter XP-80", "HP LaserJet A4" };

    private static PrintRouteDecision Decide(
        bool noDialog = true, bool silent = true, bool directPrint = true, bool alwaysPdf = false,
        string? configured = null, IReadOnlyList<string>? printers = null, string? windowsDefault = "Xprinter XP-80",
        Func<string, bool>? ready = null)
        => PrintRouter.Decide(new PrintRouteInput(alwaysPdf, noDialog, silent, directPrint, configured,
            printers ?? Printers, windowsDefault, ready ?? (_ => true)));

    [Fact]
    public void Report_print_goes_straight_to_the_configured_printer()
    {
        var d = Decide(configured: "HP LaserJet A4");
        Assert.Equal(PrintRoute.Printer, d.Route);
        Assert.Equal("HP LaserJet A4", d.PrinterName);
    }

    [Fact]
    public void Report_print_without_configured_printer_uses_the_windows_default()
    {
        var d = Decide(configured: "", windowsDefault: "Xprinter XP-80");
        Assert.Equal(PrintRoute.Printer, d.Route);
        Assert.Equal("Xprinter XP-80", d.PrinterName);
    }

    [Fact]
    public void Printer_not_connected_saves_a_pdf_never_the_dialog()
    {
        var d = Decide(configured: "HP LaserJet A4", ready: _ => false);
        Assert.Equal(PrintRoute.Pdf, d.Route);
        Assert.Contains("not connected", d.Reason);
    }

    [Fact]
    public void Configured_printer_that_no_longer_exists_saves_a_pdf()
    {
        var d = Decide(configured: "Old Printer");
        Assert.Equal(PrintRoute.Pdf, d.Route);
        Assert.Contains("not installed", d.Reason);
    }

    [Fact]
    public void Virtual_or_missing_default_printer_saves_a_pdf()
    {
        // The default is the PDF writer, which is not in the physical list.
        var d = Decide(configured: null, windowsDefault: "Microsoft Print to PDF");
        Assert.Equal(PrintRoute.Pdf, d.Route);
    }

    [Fact]
    public void No_printer_installed_saves_a_pdf()
    {
        var d = Decide(printers: Array.Empty<string>());
        Assert.Equal(PrintRoute.Pdf, d.Route);
        Assert.Equal(PrintRouter.NoPrinterInstalled, d.Reason);
    }

    [Fact]
    public void Always_save_pdf_wins_over_a_ready_printer()
        => Assert.Equal(PrintRoute.Pdf, Decide(alwaysPdf: true, configured: "HP LaserJet A4").Route);

    [Theory]
    [InlineData(false, true, true, null, "Xprinter XP-80", true, PrintRoute.Printer)]   // counter bill, ready, direct
    [InlineData(false, true, false, null, "Xprinter XP-80", true, PrintRoute.Dialog)]   // direct print switched off
    [InlineData(false, true, true, null, "Xprinter XP-80", false, PrintRoute.Dialog)]   // billing screen keeps its dialog when printer is down
    [InlineData(false, false, true, null, "Xprinter XP-80", true, PrintRoute.Dialog)]   // labels keep the dialog
    public void Billing_screens_keep_their_existing_behaviour(bool noDialog, bool silent, bool direct, string? configured,
        string def, bool ready, PrintRoute expected)
        => Assert.Equal(expected, Decide(noDialog: noDialog, silent: silent, directPrint: direct, configured: configured,
            windowsDefault: def, ready: _ => ready).Route);

    [Fact]
    public void A_no_dialog_job_never_resolves_to_the_dialog_in_any_state()
    {
        foreach (var configured in new[] { null, "", "Missing", "HP LaserJet A4" })
        foreach (var ready in new[] { true, false })
        foreach (var silent in new[] { true, false })
        foreach (var direct in new[] { true, false })
        foreach (var list in new[] { Printers, Array.Empty<string>() })
            Assert.NotEqual(PrintRoute.Dialog,
                Decide(noDialog: true, silent: silent, directPrint: direct, configured: configured, printers: list, ready: _ => ready).Route);
    }
}
