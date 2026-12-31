using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;

namespace POS.Client.Views.Reports;

public partial class ProductPurchaseReportView : UserControl
{
    private readonly ProductPurchaseReportViewModel _vm;

    public ProductPurchaseReportView(ProductPurchaseReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        RefreshKey.Attach(this, vm.RefreshCommand);
        vm.DetailsRequested += detail =>
            new ProductDetailWindow(detail) { Owner = Window.GetWindow(this) }.ShowDialog();
        vm.PropertyChanged += OnVmPropertyChanged;
        ApplySourceColumns();

        Loaded += async (_, _) =>
        {
            if (vm.InitCommand.CanExecute(null))
                await vm.InitCommand.ExecuteAsync(null);
        };
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProductPurchaseReportViewModel.ShowSourceColumn)
            or nameof(ProductPurchaseReportViewModel.ShowBillColumns))
            ApplySourceColumns();
    }

    // Columns are outside the visual tree, so their visibility cannot bind (the total cell goes with it).
    private void ApplySourceColumns()
    {
        SourceColumn.Visibility = SourceTotal.Visibility = Shown(_vm.ShowSourceColumn);
        BillsColumn.Visibility = BillsTotal.Visibility = Shown(_vm.ShowBillColumns);
        SuppliersColumn.Visibility = SuppliersTotal.Visibility = Shown(_vm.ShowBillColumns);
    }

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
}
