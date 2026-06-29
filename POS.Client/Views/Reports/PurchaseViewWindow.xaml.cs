using System.Windows;
using System.Windows.Input;
using POS.Client.Models;

namespace POS.Client.Views.Reports;

/// <summary>Read-only viewer for a posted purchase (bound to the loaded <see cref="PurchaseInvoice"/>).</summary>
public partial class PurchaseViewWindow : Window
{
    public PurchaseViewWindow(PurchaseInvoice invoice)
    {
        InitializeComponent();
        DataContext = invoice;
        GrandTotalText.Text = $"Total Bill: Rs. {invoice.GrandTotal:N2}";
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
