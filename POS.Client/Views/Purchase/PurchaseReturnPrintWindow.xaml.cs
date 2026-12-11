using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.Helpers.Printing;
using POS.Client.Models;

namespace POS.Client.Views.Purchase;

public partial class PurchaseReturnPrintWindow : Window
{
    private readonly PurchaseReturnPrintData _data;
    private readonly bool _autoPrint;
    private readonly bool _testPrint;
    private readonly FrameworkElement _printRoot;
    private readonly PrintPaper _paper;
    private readonly Task _ready = Task.CompletedTask;

    public PurchaseReturnPrintWindow(PurchaseReturnPrintData data, bool autoPrint = false, bool testPrint = false)
    {
        InitializeComponent();
        // Direct print / PDF mode: no preview flash, the bill just prints.
        PrintOutput.HideWhenAutomatic(this, autoPrint, mayShowDialog: testPrint, documentKey: PrintDocKeys.PurchaseReturn);
        _testPrint = testPrint;
        _data       = data;
        _autoPrint  = autoPrint;
        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(data.FirmName);
        DataContext = data;

        // Layout follows Settings > Business > Print Templates > Purchase Return.
        if (PrintTemplateSettings.IsA4(PrintTemplateSettings.PurchaseReturn))
        {
            A4Bill.Show(A4BillMapper.FromPurchaseReturn(data));
            _printRoot = A4Bill.Root;
            _paper = PrintPaper.A4;
            _ready = A4BillBalance.ApplyAsync(A4Bill, PrintDocKeys.PurchaseReturn, data.DocumentId);
        }
        else
        {
            var doc = new PurchaseReturnThermalDocument();
            AltHost.Child = doc;
            AltScroll.Visibility = Visibility.Visible;
            DefaultHost.Visibility = Visibility.Collapsed;
            Width = 340; Height = 750;
            Title = "Print Preview — Purchase Return (80mm)";
            _printRoot = doc.Root;
            _paper = PrintPaper.Thermal80;
        }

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
        Title    = $"Purchase Return - {_data.ReturnNo}",
        FileStem = $"PurchaseReturn-{_data.ReturnNo}",
        Paper    = _paper,
        Silent   = true,
        NoDialog = !_testPrint,   // bills never open the Windows print dialog
        Root     = _printRoot,
        DocumentKey = PrintDocKeys.PurchaseReturn,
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
