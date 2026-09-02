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

    public SaleReturnPrintWindow(SaleReturnPrintData data, bool autoPrint = false)
    {
        InitializeComponent();
        _data       = data;
        _autoPrint  = autoPrint;
        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(
                string.IsNullOrWhiteSpace(data.StoreName) ? data.FirmName : data.StoreName);
        DataContext = data;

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

    private void DoPrint()
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return;
        try
        {
            dlg.PrintTicket.PageMediaSize   = new PageMediaSize(PageMediaSizeName.ISOA5);
            dlg.PrintTicket.PageOrientation = PageOrientation.Portrait;
        }
        catch { }
        dlg.PrintVisual(PrintRoot, $"Sale Return - {_data.ReturnNo}");
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
