using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Services.Interfaces;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;
using POS.Client.Views.Sales;

namespace POS.Client.Views.Reports;

/// <summary>Reports ▸ Credit — Sale / Return: credit bills with dues, payment trail, view / print / receive.</summary>
public partial class CreditReportView : UserControl
{
    private readonly CreditReportViewModel _vm;
    private readonly IExportService _exportService;

    public CreditReportView(CreditReportViewModel vm, IExportService exportService)
    {
        InitializeComponent();
        _vm = vm;
        _exportService = exportService;
        DataContext = vm;

        _vm.ExportRequested += async (module, moduleLabel, filters, financialYearId) =>
        {
            new ExportDialog(_exportService, module, moduleLabel, filters, financialYearId)
            {
                Owner = Window.GetWindow(this),
            }.ShowDialog();
            await Task.CompletedTask;
        };

        // View → the read-only bill viewer (with the dated payment history + embedded Receive).
        _vm.ViewSaleRequested += async detail =>
        {
            var win = new SaleViewWindow(detail, _vm.CreateSettlement(detail)) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
            if (win.DidSettle) await _vm.RefreshAsync();
        };

        _vm.PrintSaleRequested += printData =>
            new SalesInvoicePrintWindow(printData, autoPrint: true) { Owner = Window.GetWindow(this) }.ShowDialog();

        _vm.ViewReturnRequested += detail =>
            new SaleReturnViewWindow(detail) { Owner = Window.GetWindow(this) }.ShowDialog();

        _vm.PrintReturnRequested += data =>
            new SaleReturnPrintWindow(data, autoPrint: true) { Owner = Window.GetWindow(this) }.ShowDialog();

        // Receive → the shared receive-payment window; refresh the dues + trail after a receipt.
        _vm.ReceivePaymentRequested += async settlement =>
        {
            bool settled = false;
            settlement.Settled += () => settled = true;
            new SettlementWindow(settlement, CreditReportConstants.ReceiveTitle) { Owner = Window.GetWindow(this) }.ShowDialog();
            if (settled && settlement.PrintRequested) await _vm.PrintSaleAsync(settlement.SaleId);
            if (settled) await _vm.RefreshAsync();
        };

        _vm.PropertyChanged += OnVmPropertyChanged;

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
            ApplyStoreColumnVisibility();
            var receive = _vm.CanReceive ? Visibility.Visible : Visibility.Collapsed;
            ReceiveColumn.Visibility = receive;
            ReceiveReturnColumn.Visibility = receive;
        };
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CreditReportViewModel.ShowStoreColumn))
            ApplyStoreColumnVisibility();
    }

    private void ApplyStoreColumnVisibility() =>
        StoreColumn.Visibility = _vm.ShowStoreColumn ? Visibility.Visible : Visibility.Collapsed;
}
