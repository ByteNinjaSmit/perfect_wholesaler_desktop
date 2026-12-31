using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using POS.Client.Services;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Purchase;

namespace POS.Client.Views.Reports;

public partial class PurchaseReportView : UserControl
{
    private readonly PurchaseReportViewModel _vm;

    private readonly IServiceProvider _services;

    public PurchaseReportView(PurchaseReportViewModel vm, IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.ViewPurchaseRequested += invoice =>
        {
            var win = new PurchaseViewWindow(invoice) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        };

        _vm.PrintPurchaseRequested += printData =>
        {
            var win = new PurchaseInvoicePrintWindow(printData, autoPrint: false, reportPreview: true) { Owner = Window.GetWindow(this) };
            win.ShowDialog();
        };

        // Supplier Accounts ▸ View: the regular Party Statement, pre-loaded for the supplier and the report's period.
        _vm.SupplierStatementRequested += (supplier, from, to) =>
        {
            var statement = _services.GetRequiredService<PartyStatementViewModel>();
            statement.PreselectSupplier(supplier.SupplierId, supplier.SupplierName, string.Empty, from, to);
            new PartyStatementWindow(statement, $"Supplier Statement — {supplier.SupplierName}",
                _services.GetRequiredService<IMessageDialogService>()) { Owner = Window.GetWindow(this) }.Show();
        };

        // Supplier Accounts ▸ Pay: shared settlement dialog; refresh the grid once money was posted.
        _vm.PaySupplierRequested += settlement =>
        {
            var settled = false;
            settlement.Settled += () => settled = true;
            new Common.SettlementWindow(settlement, "Pay Supplier") { Owner = Window.GetWindow(this) }.ShowDialog();
            if (settled) _ = _vm.RefreshAsync();
        };

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
