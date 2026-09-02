using System.Printing;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

public partial class SalesInvoicePrintWindow : Window
{
    private readonly SalesPrintData _data;
    private readonly bool           _autoPrint;

    public SalesInvoicePrintWindow(SalesPrintData data, bool autoPrint = false)
    {
        InitializeComponent();
        _data      = data;
        _autoPrint = autoPrint;
        // Stamp the authorised-signatory image (store override → business default).
        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(data.FirmName);
        DataContext = data;

        // Save + Print (F3): open the printer dialog automatically once laid out.
        if (autoPrint)
            Loaded += (_, _) => Dispatcher.BeginInvoke(
                new Action(ShowPrintDialog),
                System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void Print_Click(object sender, RoutedEventArgs e) => ShowPrintDialog();

    private void ShowPrintDialog()
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true)
        {
            // User cancelled the printer dialog — close only on auto-print flow.
            if (_autoPrint) Close();
            return;
        }

        try
        {
            // 80mm wide thermal: 302 WPF units (80 mm at 96 DPI). Height = actual content.
            dlg.PrintTicket.PageMediaSize   = new PageMediaSize(302, PrintRoot.ActualHeight);
            dlg.PrintTicket.PageOrientation = PageOrientation.Portrait;
        }
        catch { }

        dlg.PrintVisual(PrintRoot, $"Sale Invoice - {_data.BillNo}");
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
