using System.Printing;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Helpers.Printing;
using POS.Client.Views.Common.Printing;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

public partial class SalesInvoicePrintWindow : Window
{
    private readonly SalesPrintData _data;
    private readonly bool           _autoPrint;
    private readonly bool _testPrint;
    private readonly FrameworkElement _printRoot;
    private readonly PrintPaper     _paper;
    private readonly bool           _reportPreview;
    private readonly Grid?          _pageHost;
    private readonly Task           _ready = Task.CompletedTask;

    /// <param name="reportPreview">Opened from a report: review first, the Print button never shows the Windows dialog.</param>
    /// <param name="template">Paper template of this document (warehouse / franchise sale); null = the Sale Invoice template.</param>
    private readonly string _docKey;

    public SalesInvoicePrintWindow(SalesPrintData data, bool autoPrint = false, bool reportPreview = false, bool testPrint = false, string? template = null, string? docKey = null)
    {
        InitializeComponent();
        // Direct print / PDF mode: no preview flash, the bill just prints.
        _docKey = docKey ?? POS.Client.Constants.PrintDocKeys.SaleInvoice;
        PrintOutput.HideWhenAutomatic(this, autoPrint, mayShowDialog: testPrint, documentKey: _docKey);
        _testPrint = testPrint;
        _data      = data;
        _autoPrint = autoPrint;
        _reportPreview = reportPreview;
        // Stamp the authorised-signatory image (store override → business default).
        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(data.FirmName);
        DataContext = data;

        // Layout follows Settings > Business > Print Templates.
        if (PrintTemplateSettings.IsA4(template ?? PrintTemplateSettings.SaleInvoice))
        {
            var doc = new A4BillDocument();
            doc.Show(A4BillMapper.FromSale(data, _docKey));
            // The A4 page is taller than most screens: let the preview scroll.
            var pageHost = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
            pageHost.Children.Add(doc);
            _pageHost = pageHost;
            AltHost.Child = new ScrollViewer
            {
                Content = pageHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0, 12, 0, 12),
            };
            AltHost.Visibility = Visibility.Visible;
            DefaultHost.Visibility = Visibility.Collapsed;
            Width = PrintLayout.A4PreviewWindowWidth; Height = PrintLayout.A4PreviewWindowHeight;
            Title = "Print Preview — Sale Invoice (A4)";
            _printRoot = doc.Root;
            _paper = PrintPaper.A4;
            _ready = A4BillBalance.ApplyAsync(doc, _docKey, data.DocumentId);
        }
        else
        {
            _printRoot = PrintRoot;
            _paper = PrintPaper.Thermal80;   // 80 mm roll: height = actual content
        }

        if (reportPreview)
            PrintPreviewChrome.ApplyReportFooter(PrintButton, SavePdfButton, CloseButton);
        if (_pageHost != null)
            A4BillBalance.AfterLoaded(this, _ready, () => PrintPreviewChrome.ShowPagedPreview(_pageHost, _printRoot, BuildJob()));

        // Save + Print (F3): print automatically once laid out.
        if (autoPrint)
            A4BillBalance.AfterLoaded(this, _ready, PrintBill);
    }

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Print_Click(object sender, RoutedEventArgs e) => PrintBill();

    private PrintJob BuildJob() => new()
    {
        DocumentKey = _docKey,
        Title    = $"Sale Invoice - {_data.BillNo}",
        FileStem = $"SaleInvoice-{_data.BillNo}",
        Paper    = _paper,
        Silent   = true,
        NoDialog = !_testPrint,   // bills never open the Windows print dialog
        Root     = _printRoot,
    };

    private async void PrintBill()
    {
        await _ready;
        var result = PrintOutput.Print(BuildJob());
        // Close once the document left the app; on failure keep the preview (auto-print flow closes).
        if (result.Done || _autoPrint) Close();
    }

    private async void SavePdf_Click(object sender, RoutedEventArgs e)
    {
        await _ready;
        PrintOutput.SavePdf(BuildJob());
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
