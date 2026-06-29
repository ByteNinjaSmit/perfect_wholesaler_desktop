using System.Windows;
using System.Windows.Input;
using POS.Client.Models;

namespace POS.Client.Views.Reports;

/// <summary>Read-only viewer for a posted sale (bound to the loaded <see cref="SaleDetail"/>).</summary>
public partial class SaleViewWindow : Window
{
    public SaleViewWindow(SaleDetail detail)
    {
        InitializeComponent();
        DataContext = detail;

        decimal grand = detail.Summary == null
            ? 0
            : (detail.Summary.GrandTotal > 0 ? detail.Summary.GrandTotal : detail.Summary.FinalAmount);
        GrandTotalText.Text = $"Total Bill: Rs. {grand:N2}";
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
