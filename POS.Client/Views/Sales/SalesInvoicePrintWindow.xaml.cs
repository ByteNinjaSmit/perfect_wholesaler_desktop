using System.Printing;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Models;

namespace POS.Client.Views.Sales;

public partial class SalesInvoicePrintWindow : Window
{
    private readonly SalesPrintData _data;

    public SalesInvoicePrintWindow(SalesPrintData data)
    {
        InitializeComponent();
        _data = data;
        DataContext = data;
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return;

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
