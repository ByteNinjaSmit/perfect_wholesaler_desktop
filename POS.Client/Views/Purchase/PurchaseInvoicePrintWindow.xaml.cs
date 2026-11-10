using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Purchase;

public partial class PurchaseInvoicePrintWindow : Window
{
    private readonly PurchasePrintData _data;
    private readonly bool _autoPrint;
    private readonly FrameworkElement _printRoot;
    private readonly PrintPaper _paper;

    public PurchaseInvoicePrintWindow(PurchasePrintData data, bool autoPrint = false)
    {
        InitializeComponent();
        _data      = data;
        _autoPrint = autoPrint;
        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(data.FirmName);
        DataContext = data;

        // Layout follows Settings > Business > Print Templates > Purchase.
        if (PrintTemplateSettings.IsA5(PrintTemplateSettings.Purchase))
        {
            _printRoot = PrintRoot;
            _paper = PrintPaper.A5;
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

        if (autoPrint)
            Loaded += (_, _) => DoPrint();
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
        Title    = $"Purchase Invoice - {_data.BillNo}",
        FileStem = $"PurchaseInvoice-{_data.BillNo}",
        Paper    = _paper,
        Root     = _printRoot,
    };

    private void DoPrint()
    {
        if (PrintOutput.Print(BuildJob()).Done) Close();
    }

    private void SavePdf_Click(object sender, RoutedEventArgs e) => PrintOutput.SavePdf(BuildJob());

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
