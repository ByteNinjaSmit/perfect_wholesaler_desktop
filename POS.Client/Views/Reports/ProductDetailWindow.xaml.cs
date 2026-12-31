using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;
using POS.Client.Views.Purchase;

namespace POS.Client.Views.Reports;

/// <summary>Details of one product. Code-behind only opens the bill viewers the view model asks for.</summary>
public partial class ProductDetailWindow : Window
{
    public ProductDetailWindow(ProductDetailViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        PartyColumn.Header = vm.PartyHeader;
        AmountColumn.Header = vm.AmountHeader;
        RefreshKey.Attach(this, vm.State.RetryCommand);

        vm.SaleBillRequested += sale => new SaleViewWindow(sale) { Owner = this }.ShowDialog();
        vm.PurchaseBillRequested += purchase => new PurchaseViewWindow(purchase) { Owner = this }.ShowDialog();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Close();
        };
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
