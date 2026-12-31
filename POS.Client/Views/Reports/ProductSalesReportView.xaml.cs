using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;

namespace POS.Client.Views.Reports;

public partial class ProductSalesReportView : UserControl
{
    public ProductSalesReportView(ProductSalesReportViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        RefreshKey.Attach(this, vm.RefreshCommand);
        vm.DetailsRequested += detail =>
            new ProductDetailWindow(detail) { Owner = Window.GetWindow(this) }.ShowDialog();

        Loaded += async (_, _) =>
        {
            if (vm.InitCommand.CanExecute(null))
                await vm.InitCommand.ExecuteAsync(null);
        };
    }
}
