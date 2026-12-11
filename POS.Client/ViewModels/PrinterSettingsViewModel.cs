using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.ViewModels;

/// <summary>
/// Settings ▸ Printer Settings: this PC's printer, PDF folder, direct-print switch and test
/// prints. Saved locally (print-settings.json), not on the server, so it is separate from the
/// business profile and open to every user who prints bills on this computer.
/// </summary>
public partial class PrinterSettingsViewModel : ObservableObject
{
    public const string DefaultPrinterLabel = "(Windows default printer)";
    /// <summary>A4 printer choice meaning "same printer as the bill printer".</summary>
    public const string SameAsBillPrinterLabel = "(Same as printer above)";
    private const string ThermalLabel = "Thermal 80 mm";
    private const string A4Label = "A4";

    public IReadOnlyList<string> PrinterOptions { get; private set; } = new[] { DefaultPrinterLabel };
    [ObservableProperty] private string _selectedPrinter = DefaultPrinterLabel;
    public IReadOnlyList<string> A4PrinterOptions { get; private set; } = new[] { SameAsBillPrinterLabel };
    [ObservableProperty] private string _selectedA4Printer = SameAsBillPrinterLabel;
    [ObservableProperty] private string _a4TargetInfo = string.Empty;
    [ObservableProperty] private bool _alwaysSavePdf;
    [ObservableProperty] private bool _directPrint = true;
    [ObservableProperty] private string _pdfFolder = string.Empty;
    [ObservableProperty] private string _printerInfo = string.Empty;
    /// <summary>Per-document rows (Bills / Labels / Reports) below the Default settings.</summary>
    public IReadOnlyList<PrintDocGroupViewModel> DocumentGroups { get; private set; } = Array.Empty<PrintDocGroupViewModel>();
    public string DefaultPdfFolder => PrintOutputSettings.DefaultPdfFolder;

    public PrinterSettingsViewModel() => Load();

    private string BillPrinterChoice => SelectedPrinter == DefaultPrinterLabel ? string.Empty : SelectedPrinter;
    private string A4PrinterChoice => SelectedA4Printer == SameAsBillPrinterLabel ? string.Empty : SelectedA4Printer;

    partial void OnSelectedPrinterChanged(string value) => RefreshA4Target();
    partial void OnSelectedA4PrinterChanged(string value) => RefreshA4Target();
    partial void OnAlwaysSavePdfChanged(bool value) => RefreshA4Target();

    private void RefreshA4Target()
        => A4TargetInfo = PrintOutput.A4TargetText(A4PrinterChoice, BillPrinterChoice, AlwaysSavePdf);

    /// <summary>Re-reads printers and saved choices (called on open and by Refresh).</summary>
    public void Load()
    {
        var names = PrintOutput.GetPhysicalPrinterNames();
        PrinterOptions = new[] { DefaultPrinterLabel }.Concat(names).ToList();
        OnPropertyChanged(nameof(PrinterOptions));
        SelectedPrinter = !string.IsNullOrWhiteSpace(PrintOutputSettings.PrinterName)
                          && names.Contains(PrintOutputSettings.PrinterName, StringComparer.OrdinalIgnoreCase)
            ? PrintOutputSettings.PrinterName : DefaultPrinterLabel;
        A4PrinterOptions = new[] { SameAsBillPrinterLabel }.Concat(names).ToList();
        OnPropertyChanged(nameof(A4PrinterOptions));
        SelectedA4Printer = !string.IsNullOrWhiteSpace(PrintOutputSettings.A4PrinterName)
                            && names.Contains(PrintOutputSettings.A4PrinterName, StringComparer.OrdinalIgnoreCase)
            ? PrintOutputSettings.A4PrinterName : SameAsBillPrinterLabel;
        AlwaysSavePdf = PrintOutputSettings.AlwaysSavePdf;
        DirectPrint = PrintOutputSettings.DirectPrint;
        PdfFolder = PrintOutputSettings.PdfFolder;
        RefreshA4Target();
        PrinterInfo = names.Count == 0
            ? "No physical printer found on this PC - every print is saved as a PDF."
            : $"{names.Count} printer(s) found. Current output: {PrintOutput.StatusText()}.";
        DocumentGroups = BuildDocumentGroups(names);
        OnPropertyChanged(nameof(DocumentGroups));
    }

    private static IReadOnlyList<PrintDocGroupViewModel> BuildDocumentGroups(IReadOnlyList<string> printers)
        => PrintDocCatalog.All
            .GroupBy(e => e.Group)
            .Select(g => new PrintDocGroupViewModel(g.Key.ToString(), g.Select(e => new PrintDocRowViewModel(
                e,
                PrintOutputSettings.Documents.GetValueOrDefault(e.Key),
                printers,
                e.Template == null ? e.FixedPaper : Layout(e.Template()))).ToList()))
            .ToList();

    private static string Layout(string template) => PrintTemplateSettings.IsA4(template) ? A4Label : ThermalLabel;

    [RelayCommand]
    private void SavePrinterSettings()
    {
        try
        {
            var folder = string.Equals(PdfFolder?.Trim(), DefaultPdfFolder, StringComparison.OrdinalIgnoreCase) ? string.Empty : PdfFolder;
            var documents = DocumentGroups.SelectMany(g => g.Rows).ToDictionary(r => r.Key, r => r.ToProfile());
            PrintOutputSettings.SaveLocal(BillPrinterChoice, folder, AlwaysSavePdf, DirectPrint, A4PrinterChoice, documents);
            Services.PrinterStatusMonitor.Instance.Refresh();
            PdfFolder = PrintOutputSettings.PdfFolder;
            PrinterInfo = $"Saved. Current output: {PrintOutput.StatusText()}.";
        }
        catch (Exception ex) { PrinterInfo = "Could not save printer settings: " + ex.Message; }
    }

    [RelayCommand]
    private void TestPrint(string? kind)
    {
        // Test exactly what is on screen: the printer choices are saved first.
        SavePrinterSettings();
        TestPrintRunner.Run(kind);
    }

    [RelayCommand] private void OpenPdfFolder() => PrintOutput.OpenPdfFolder();
    [RelayCommand] private void RefreshPrinters() => Load();
}
