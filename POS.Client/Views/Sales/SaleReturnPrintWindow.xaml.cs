using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

public partial class SaleReturnPrintWindow : Window
{
    private readonly SaleReturnPrintData _data;
    private readonly bool _autoPrint;
    private readonly bool _isA5;
    private readonly FrameworkElement _printRoot;

    public SaleReturnPrintWindow(SaleReturnPrintData data, bool autoPrint = false)
    {
        InitializeComponent();
        _data      = data;
        _autoPrint = autoPrint;

        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(
                string.IsNullOrWhiteSpace(data.StoreName) ? data.FirmName : data.StoreName);
        DataContext = data;

        // Layout follows the business "Sale Return" print-template setting.
        _isA5 = PrintTemplateSettings.IsA5(PrintTemplateSettings.SaleReturn);
        ThermalRoot.Visibility = _isA5 ? Visibility.Collapsed : Visibility.Visible;
        A5Root.Visibility      = _isA5 ? Visibility.Visible : Visibility.Collapsed;
        _printRoot = _isA5 ? A5Root : ThermalRoot;
        Title = _isA5 ? "Print Preview — Sale Return (A5)" : "Print Preview — Sale Return Receipt (80mm)";

        if (autoPrint)
            Loaded += (_, _) => Dispatcher.BeginInvoke(
                new Action(DoPrint),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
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
        Paper    = _isA5 ? PrintPaper.A5 : PrintPaper.Thermal80,
        Silent   = true,
        Root     = _printRoot,
    };

    private void DoPrint()
    {
        var result = PrintOutput.Print(BuildJob());
        if (result.Done || _autoPrint) Close();
    }

    private void SavePdf_Click(object sender, RoutedEventArgs e) => PrintOutput.SavePdf(BuildJob());

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
