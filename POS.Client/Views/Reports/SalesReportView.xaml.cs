using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using POS.Client.Services.Interfaces;
using POS.Client.Views.Common;
using POS.Client.Views.Sales;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class SalesReportView : UserControl
{
    private readonly SalesReportViewModel _vm;
    private readonly IExportService _exportService;

    public SalesReportView(SalesReportViewModel vm, IExportService exportService)
    {
        InitializeComponent();
        _vm = vm;
        _exportService = exportService;
        DataContext = vm;

        _vm.ExportRequested += async (module, moduleLabel, filters, financialYearId) =>
        {
            var dialog = new ExportDialog(_exportService, module, moduleLabel, filters, financialYearId)
            {
                Owner = Window.GetWindow(this),
            };
            dialog.ShowDialog();
            await Task.CompletedTask;
        };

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
            var win = new SalesInvoicePrintWindow(printData, autoPrint: false, reportPreview: true)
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
