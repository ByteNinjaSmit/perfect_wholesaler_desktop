using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Views.Sales;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class SalesReportView : UserControl
{
    private readonly SalesReportViewModel _vm;

    public SalesReportView(SalesReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.ViewSaleRequested += async detail =>
        {
            var settlement = _vm.CreateSettlement(detail);
            var win = new SaleViewWindow(detail, settlement) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
            // A recorded settlement changes paid/pending — refresh the list.
            if (win.DidSettle && _vm.RefreshCommand.CanExecute(null))
                await _vm.RefreshCommand.ExecuteAsync(null);
        };

        _vm.PrintSaleRequested += printData =>
        {
            var win = new SalesInvoicePrintWindow(printData, autoPrint: true)
            {
                Owner = Window.GetWindow(this)
            };
            win.ShowDialog();
        };

        // Store column lives outside the visual tree, so its visibility can't bind
        // directly — mirror the view model's ShowStoreColumn flag in code.
        _vm.PropertyChanged += OnVmPropertyChanged;

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
            ApplyStoreColumnVisibility();
        };
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SalesReportViewModel.ShowStoreColumn))
            ApplyStoreColumnVisibility();
    }

    private void ApplyStoreColumnVisibility() =>
        StoreColumn.Visibility = _vm.ShowStoreColumn ? Visibility.Visible : Visibility.Collapsed;
}
