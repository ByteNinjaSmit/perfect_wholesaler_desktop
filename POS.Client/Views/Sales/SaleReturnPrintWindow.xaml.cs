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
                System.Windows.Threading.DispatcherPriority.Loaded);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F2) { DoPrint(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Print_Click(object sender, RoutedEventArgs e) => DoPrint();

    private void DoPrint()
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true)
        {
            if (_autoPrint) Close();
            return;
        }
        try
        {
            if (_isA5)
            {
                dlg.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA5);
            }
            else
            {
                // 80mm wide thermal: 302 WPF units (80 mm at 96 DPI). Height = actual content.
                dlg.PrintTicket.PageMediaSize = new PageMediaSize(302, _printRoot.ActualHeight);
            }
            dlg.PrintTicket.PageOrientation = PageOrientation.Portrait;
        }
        catch { }
        dlg.PrintVisual(_printRoot, $"Sale Return - {_data.ReturnNo}");
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
