using System.Windows;
using System.Windows.Controls;
using POS.Client.Constants;
using POS.Client.Helpers;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common;
using POS.Client.Views.Common.BillDetail;
using POS.Client.Views.Sales;

namespace POS.Client.Views.Reports;

/// <summary>Reports ▸ Warehouse Sale List — bills + customer accounts of the head-office warehouse (central users).</summary>
public partial class WarehouseSaleReportView : UserControl
{
    private readonly WarehouseSaleReportViewModel _vm;

    /// <summary>The Sale Bill button is a split-style chooser: a click opens its customer / office / both menu under the button.</summary>
    private void SaleBillButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        menu.PlacementTarget = button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    public WarehouseSaleReportView(WarehouseSaleReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // View → the shared read-only bill viewer (dated payment history included).
        _vm.ViewBillRequested += document => BillDetailWindow.ShowModal(document, this);

        // Receive → the shared receive-payment window (F2 save, F3 save & print); refresh + print after a receipt.
        _vm.ReceivePaymentRequested += async settlement =>
        {
            bool settled = false;
            settlement.Settled += () => settled = true;
            new SettlementWindow(settlement, WarehouseReportConstants.ReceiveTitle) { Owner = Window.GetWindow(this) }.ShowDialog();
            if (settled && settlement.PrintRequested) await _vm.PrintSaleAsync(settlement.SaleId);
            if (settled) await _vm.RefreshAsync();
        };

        // Sale bill copy: paper follows the Warehouse Sale template (A4 by default); PDF without a printer.
        _vm.PrintSaleRequested += printData =>
            new SalesInvoicePrintWindow(printData, autoPrint: false, reportPreview: true, template: PrintTemplateSettings.WarehouseSale, docKey: POS.Client.Constants.PrintDocKeys.WarehouseSale) { Owner = Window.GetWindow(this) }.ShowDialog();

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
