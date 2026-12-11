using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Helpers.Printing;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

public partial class SaleReturnPrintWindow : Window
{
    private readonly SaleReturnPrintData _data;
    private readonly bool _autoPrint;
    private readonly bool _testPrint;
    private readonly bool _isA4;
    private readonly FrameworkElement _printRoot;
    private readonly bool _reportPreview;
    private readonly string _docKey;
    private readonly Task _ready = Task.CompletedTask;

    /// <param name="reportPreview">Opened from a report: review first, the Print button never shows the Windows dialog.</param>
    public SaleReturnPrintWindow(SaleReturnPrintData data, bool autoPrint = false, bool reportPreview = false, bool testPrint = false,
        string docKey = PrintDocKeys.SaleReturn)
    {
        InitializeComponent();
        // Direct print / PDF mode: no preview flash, the bill just prints.
        PrintOutput.HideWhenAutomatic(this, autoPrint, mayShowDialog: testPrint, documentKey: docKey);
        _docKey = docKey;
        _testPrint = testPrint;
        _data      = data;
        _autoPrint = autoPrint;
        _reportPreview = reportPreview;

        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(
                string.IsNullOrWhiteSpace(data.StoreName) ? data.FirmName : data.StoreName);
        DataContext = data;

        // Layout follows the business "Sale Return" print-template setting.
        _isA4 = PrintTemplateSettings.IsA4(PrintTemplateSettings.SaleReturn);
        ThermalRoot.Visibility = _isA4 ? Visibility.Collapsed : Visibility.Visible;
        A4Root.Visibility      = _isA4 ? Visibility.Visible : Visibility.Collapsed;
        _printRoot = _isA4 ? A4Root.Root : ThermalRoot;
        if (_isA4)
        {
            A4Root.Show(A4BillMapper.FromSaleReturn(data));
            _ready = A4BillBalance.ApplyAsync(A4Root, docKey, data.DocumentId);
        }
        Title = _isA4 ? "Print Preview — Sale Return (A4)" : "Print Preview — Sale Return Receipt (80mm)";
        if (_isA4) { Width = PrintLayout.A4PreviewWindowWidth; Height = PrintLayout.A4PreviewWindowHeight; }

        if (reportPreview)
            PrintPreviewChrome.ApplyReportFooter(PrintButton, SavePdfButton, CloseButton);
        if (_isA4)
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
        Title    = $"Sale Return - {_data.ReturnNo}",
        FileStem = $"SaleReturn-{_data.ReturnNo}",
        Paper    = _isA4 ? PrintPaper.A4 : PrintPaper.Thermal80,
        Silent   = true,
        NoDialog = !_testPrint,   // bills never open the Windows print dialog
        Root     = _printRoot,
        DocumentKey = _docKey,
    };

    private async void DoPrint()
    {
        await _ready;
        var result = PrintOutput.Print(BuildJob());
        if (result.Done || _autoPrint) Close();
    }

    private async void SavePdf_Click(object sender, RoutedEventArgs e)
    {
        await _ready;
        PrintOutput.SavePdf(BuildJob());
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
