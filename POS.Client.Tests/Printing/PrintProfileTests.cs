using System.IO;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Printing;

public class PrintProfileTests
{
    private static readonly PrintDefaults Defaults = new("Counter", "Office A4", AlwaysSavePdf: false, DirectPrint: true);

    [Fact]
    public void NoDocumentRow_UsesDefaults()
    {
        var a4 = PrintProfileResolver.Resolve(Defaults, null, PrintPaper.A4);
        var thermal = PrintProfileResolver.Resolve(Defaults, null, PrintPaper.Thermal80);

        Assert.Equal("Office A4", a4.PrinterName);
        Assert.Equal("Counter", thermal.PrinterName);
        Assert.False(a4.SaveAsPdf);
        Assert.True(a4.DirectPrint);
        Assert.False(a4.ForceDirect);
    }

    [Fact]
    public void DocumentPrinter_WinsOverDefaults()
    {
        var p = PrintProfileResolver.Resolve(Defaults, new DocPrintProfile { PrinterName = "Back office" }, PrintPaper.A4);

        Assert.Equal("Back office", p.PrinterName);
        Assert.Equal("Back office", p.A4PrinterName);
    }

    [Fact]
    public void DocumentPrinterNotInstalled_FallsBackToDefault()
    {
        var p = PrintProfileResolver.Resolve(Defaults, new DocPrintProfile { PrinterName = "Removed" }, PrintPaper.A4,
            installed: new[] { "Counter", "Office A4" });

        Assert.Equal("Office A4", p.PrinterName);
    }

    [Theory]
    [InlineData(PrintOutputModes.Pdf, false, true)]
    [InlineData(PrintOutputModes.Print, true, false)]
    [InlineData(null, true, true)]
    public void DocumentOutput_OverridesAlwaysSavePdf(string? output, bool globalPdf, bool expected)
    {
        var p = PrintProfileResolver.Resolve(Defaults with { AlwaysSavePdf = globalPdf },
            new DocPrintProfile { Output = output }, PrintPaper.A4);

        Assert.Equal(expected, p.SaveAsPdf);
    }

    [Fact]
    public void ForcedPdf_WinsOverDocumentRow()
    {
        var p = PrintProfileResolver.Resolve(Defaults, new DocPrintProfile { Output = PrintOutputModes.Print },
            PrintPaper.A4, forcePdf: true);

        Assert.True(p.SaveAsPdf);
    }

    [Fact]
    public void OldFormatFile_LoadsAsDefaultWithoutDocuments()
    {
        var path = TempFile();
        File.WriteAllText(path, "{\"PrinterName\":\"Counter\",\"AlwaysSavePdf\":true}");

        var file = PrintSettingsFile.Read(path)!;

        Assert.Equal("Counter", file.PrinterName);
        Assert.True(file.AlwaysSavePdf);
        Assert.Null(file.Documents);
        File.Delete(path);
    }

    [Fact]
    public void Documents_RoundTripWithTopLevelFields()
    {
        var path = TempFile();
        new PrintSettingsFile
        {
            Version = PrintSettingsFile.CurrentVersion,
            PrinterName = "Counter",
            Documents = new() { [PrintDocKeys.FranchiseSale] = new DocPrintProfile { PrinterName = "Office A4", DirectPrint = false } },
        }.Write(path);

        var file = PrintSettingsFile.Read(path)!;

        Assert.Equal("Counter", file.PrinterName);
        var doc = file.Documents![PrintDocKeys.FranchiseSale];
        Assert.Equal("Office A4", doc.PrinterName);
        Assert.False(doc.DirectPrint);
        File.Delete(path);
    }

    [Fact]
    public void Row_KeepsMissingPrinterAndRoundTrips()
    {
        var entry = PrintDocCatalog.All.Single(e => e.Key == PrintDocKeys.BarcodeLabels);
        var saved = new DocPrintProfile { PrinterName = "Unplugged", Output = PrintOutputModes.Pdf, DirectPrint = true };

        var profile = new PrintDocRowViewModel(entry, saved, new[] { "Counter" }, "Label size").ToProfile();

        Assert.Equal("Unplugged", profile.PrinterName);
        Assert.Equal(PrintOutputModes.Pdf, profile.Output);
        Assert.True(profile.DirectPrint);
    }

    [Fact]
    public void UntouchedRow_SavesNothing()
    {
        var entry = PrintDocCatalog.All.Single(e => e.Key == PrintDocKeys.SaleInvoice);

        var profile = new PrintDocRowViewModel(entry, null, new[] { "Counter" }, "A4").ToProfile();

        Assert.True(profile.IsEmpty());
    }

    [Fact]
    public void Catalogue_KeysAreUniqueAndEveryTestKindRuns()
    {
        Assert.Equal(PrintDocCatalog.All.Count, PrintDocCatalog.All.Select(e => e.Key).Distinct().Count());
        Assert.All(PrintDocCatalog.All.Where(e => e.TestKind != null), e => Assert.True(TestPrintRunner.CanRun(e.TestKind!)));
    }

    private static string TempFile() => Path.Combine(Path.GetTempPath(), $"print-settings-{Guid.NewGuid():N}.json");
}
