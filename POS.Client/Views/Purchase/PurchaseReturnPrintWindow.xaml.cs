using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Helpers;
using POS.Client.Models;

namespace POS.Client.Views.Purchase;

public partial class PurchaseReturnPrintWindow : Window
{
    private readonly PurchaseReturnPrintData _data;
    private readonly bool _autoPrint;

    public PurchaseReturnPrintWindow(PurchaseReturnPrintData data, bool autoPrint = false)
    {
        InitializeComponent();
        _data       = data;
        _autoPrint  = autoPrint;
        if (string.IsNullOrWhiteSpace(data.SignatureUrl))
            data.SignatureUrl = PrintBranding.ResolveSignature(data.FirmName);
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
        catch { /* printer may not support A5 ticket — proceed anyway */ }

        dlg.PrintVisual(PrintRoot, $"Purchase Return - {_data.ReturnNo}");
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
