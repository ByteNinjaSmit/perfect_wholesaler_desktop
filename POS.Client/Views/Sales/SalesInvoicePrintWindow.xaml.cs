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
            dlg.PrintTicket.PageMediaSize   = new PageMediaSize(PageMediaSizeName.ISOA5);
            dlg.PrintTicket.PageOrientation = PageOrientation.Portrait;
        }
        catch { /* printer may not support A5 ticket — proceed anyway */ }

        dlg.PrintVisual(PrintRoot, $"Sale Invoice - {_data.BillNo}");
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
