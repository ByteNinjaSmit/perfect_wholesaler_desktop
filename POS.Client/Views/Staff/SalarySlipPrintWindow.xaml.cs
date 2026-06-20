using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;

namespace POS.Client.Views.Staff;

public partial class SalarySlipPrintWindow : Window
{
    private readonly SalarySlipPrintData _data;

    public SalarySlipPrintWindow(SalarySlipPrintData data, bool autoPrint = false)
    {
        InitializeComponent();
        _data = data;
        DataContext = data;
        if (autoPrint) Loaded += (_, _) => DoPrint();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F2) { DoPrint(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Print_Click(object sender, RoutedEventArgs e) => DoPrint();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void DoPrint()
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return;
        try
        {
            dlg.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4);
            dlg.PrintTicket.PageOrientation = PageOrientation.Portrait;
        }
        catch { }

        // Scale the slip to the printable area width so nothing clips on A4.
        var area = dlg.PrintableAreaWidth;
        var original = PrintRoot.LayoutTransform;
        if (area > 0 && PrintRoot.ActualWidth > 0)
        {
            var scale = Math.Min(1.0, area / PrintRoot.ActualWidth);
            if (scale < 1.0) PrintRoot.LayoutTransform = new System.Windows.Media.ScaleTransform(scale, scale);
        }

        PrintRoot.UpdateLayout();
        dlg.PrintVisual(PrintRoot, $"Salary Slip - {_data.StaffName} - {_data.PeriodLabel}");
        PrintRoot.LayoutTransform = original;
        Close();
    }
}
