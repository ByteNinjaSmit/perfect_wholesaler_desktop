using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Helpers.Printing;
using POS.Client.Models;

namespace POS.Client.Views.Purchase;

public partial class PurchaseInvoicePrintWindow : Window
{
    private readonly PurchasePrintData _data;
    private readonly bool _autoPrint;
    private readonly bool _testPrint;
    private readonly FrameworkElement _printRoot;
    private readonly PrintPaper _paper;
    private readonly bool _reportPreview;
    private readonly Task _ready = Task.CompletedTask;

    /// <param name="reportPreview">Opened from a report: review first, the Print button never shows the Windows dialog.</param>
    /// <param name="template">Paper template of this document (franchise purchase); null = the Purchase template.</param>
    private readonly string _docKey;

    public PurchaseInvoicePrintWindow(PurchasePrintData data, bool autoPrint = false, bool reportPreview = false, bool testPrint = false, string? template = null, string? docKey = null)
    {
        InitializeComponent();
        // Direct print / PDF mode: no preview flash, the bill just prints.
        _docKey = docKey ?? POS.Client.Constants.PrintDocKeys.Purchase;
        PrintOutput.HideWhenAutomatic(this, autoPrint, mayShowDialog: testPrint, documentKey: _docKey);
        _testPrint = testPrint;
        _data      = data;
        _autoPrint = autoPrint;
        _reportPreview = reportPreview;
        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(data.FirmName);
        DataContext = data;

        // Layout follows Settings > Business > Print Templates.
        if (PrintTemplateSettings.IsA4(template ?? PrintTemplateSettings.Purchase))
        {
            A4Bill.Show(A4BillMapper.FromPurchase(data));
            _printRoot = A4Bill.Root;
            _paper = PrintPaper.A4;
            _ready = A4BillBalance.ApplyAsync(A4Bill, _docKey, data.DocumentId);
        }
        else
        {
            var doc = new PurchaseInvoiceThermalDocument();
            AltHost.Child = doc;
            AltScroll.Visibility = Visibility.Visible;
            DefaultHost.Visibility = Visibility.Collapsed;
            Width = 340; Height = 750;
            Title = "Print Preview — Purchase Invoice (80mm)";
            _printRoot = doc.Root;
            _paper = PrintPaper.Thermal80;
        }

        if (reportPreview)
            PrintPreviewChrome.ApplyReportFooter(PrintButton, SavePdfButton, CloseButton);
        if (_paper == PrintPaper.A4)
            A4BillBalance.AfterLoaded(this, _ready, () => PrintPreviewChrome.ShowPagedPreview(PreviewHost, _printRoot, BuildJob()));

        if (autoPrint)
            A4BillBalance.AfterLoaded(this, _ready, DoPrint);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F2) { DoPrint(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Print_Click(object sender, RoutedEventArgs e) => DoPrint();

    private PrintJob BuildJob() => new()
    {
        DocumentKey = _docKey,
        Title    = $"Purchase Invoice - {_data.BillNo}",
        FileStem = $"PurchaseInvoice-{_data.BillNo}",
        Paper    = _paper,
        Silent   = true,
        NoDialog = !_testPrint,   // bills never open the Windows print dialog
        Root     = _printRoot,
    };

    private async void DoPrint()
    {
        await _ready;
        var result = PrintOutput.Print(BuildJob());
        // Auto-print may run off-screen: close then, or the hidden window would linger.
        if (result.Done || _autoPrint) Close();
    }

    private async void SavePdf_Click(object sender, RoutedEventArgs e)
    {
        await _ready;
        PrintOutput.SavePdf(BuildJob());
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
