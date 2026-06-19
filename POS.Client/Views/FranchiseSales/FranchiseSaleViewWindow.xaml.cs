using System.Windows;
using System.Windows.Input;
using POS.Client.Models;

namespace POS.Client.Views.FranchiseSales;

/// <summary>
/// Read-only viewer for a posted (confirmed/estimate) franchise sale. Bound to the
/// loaded <see cref="SaleDetail"/>; the only action is Close. Held drafts are NOT shown
/// here — they load straight into the editable Franchise Sale Invoice form instead.
/// </summary>
public partial class FranchiseSaleViewWindow : Window
{
    public FranchiseSaleViewWindow(SaleDetail detail, string warehouseName, string storeName)
    {
        InitializeComponent();
        DataContext = detail;

        WarehouseText.Text = string.IsNullOrWhiteSpace(warehouseName) ? "Warehouse (Central)" : warehouseName;
        StoreText.Text     = string.IsNullOrWhiteSpace(storeName) ? "—" : storeName;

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
