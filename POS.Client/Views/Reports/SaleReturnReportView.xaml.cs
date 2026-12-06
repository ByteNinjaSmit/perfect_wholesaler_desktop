using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Views.Common;
using POS.Client.Views.Sales;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class SaleReturnReportView : UserControl
{
    private readonly SaleReturnReportViewModel _vm;

    public SaleReturnReportView(SaleReturnReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Double-click / View → the existing read-only sale-return viewer.
        _vm.ViewReturnRequested += detail =>
            new SaleReturnViewWindow(detail) { Owner = Window.GetWindow(this) }.ShowDialog();

        _vm.PrintReturnRequested += data =>
            new SaleReturnPrintWindow(data, autoPrint: true) { Owner = Window.GetWindow(this) }.ShowDialog();

        // Exchange Dues ▸ Receive → the shared receive-payment window; refresh cards + grid after a receipt.
        _vm.ReceivePaymentRequested += async settlement =>
        {
            bool settled = false;
            settlement.Settled += () => settled = true;
            new SettlementWindow(settlement, SaleReturnReportConstants.ReceiveDueTitle)
            {
                Owner = Window.GetWindow(this)
            }.ShowDialog();
            if (settled) await _vm.RefreshAsync();
        };

        // Store column lives outside the visual tree — mirror ShowStoreColumn in code.
        _vm.PropertyChanged += OnVmPropertyChanged;

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
            ApplyStoreColumnVisibility();
            var receive = _vm.CanReceiveDue ? Visibility.Visible : Visibility.Collapsed;
            ReceiveDueColumn.Visibility = receive;
            ReceiveDueReturnsColumn.Visibility = receive;
        };
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SaleReturnReportViewModel.ShowStoreColumn))
            ApplyStoreColumnVisibility();
    }

    private void ApplyStoreColumnVisibility() =>
        StoreColumn.Visibility = _vm.ShowStoreColumn ? Visibility.Visible : Visibility.Collapsed;
}
