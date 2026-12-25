using System.Windows;
using System.Windows.Controls;
using POS.Client.Helpers;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.FranchiseSales;
using POS.Client.Views.Purchase;
using POS.Client.Views.Sales;

namespace POS.Client.Views.Reports;

public partial class FranchiseReportView : UserControl
{
    private readonly FranchiseReportViewModel _vm;

    public FranchiseReportView(FranchiseReportViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Reuse the existing read-only franchise-sale viewer.
        _vm.ViewFranchiseRequested += (detail, warehouseName, storeName) =>
        {
            var win = new FranchiseSaleViewWindow(detail, warehouseName, storeName)
            {
                Owner = Window.GetWindow(this)
            };
            win.ShowDialog();
        };

        // Receive payment against a credit franchise bill; refresh the list after a receipt.
        _vm.ReceivePaymentRequested += settlement =>
        {
            bool settled = false;
            settlement.Settled += () => settled = true;
            var win = new Common.SettlementWindow(settlement, "Receive Franchise Payment")
            {
                Owner = Window.GetWindow(this)
            };
            win.ShowDialog();
            if (settled) _ = _vm.RefreshAsync();
        };

        // Receive from a whole branch (Branch Accounts row button): oldest bills are settled first by the server.
        _vm.ReceiveBranchRequested += branchReceive =>
        {
            var settled = false;
            branchReceive.Settled += () => settled = true;
            new BranchReceiveWindow(branchReceive) { Owner = Window.GetWindow(this) }.ShowDialog();
            if (settled) _ = _vm.RefreshAsync();
        };

        // Old balance of a branch (Branch Accounts row button, or Receive on a branch with no dues).
        _vm.EditOpeningBalance = (branchName, current) =>
            BranchOpeningBalanceDialog.Prompt(Window.GetWindow(this), branchName, current);

        // Branch statement (receivable ledger) — View row action / "View Statement" button of Branch Accounts.
        _vm.BranchStatementRequested += statement =>
            new BranchStatementWindow(statement) { Owner = Window.GetWindow(this) }.Show();

        // Warehouse Sale copy (tax invoice) — head office only, gated in the VM.
        _vm.PrintSaleRequested += sale =>
            new SalesInvoicePrintWindow(sale, autoPrint: false, reportPreview: true, template: PrintTemplateSettings.FranchiseSale, docKey: POS.Client.Constants.PrintDocKeys.FranchiseSale)
            {
                Owner = Window.GetWindow(this)
            }.ShowDialog();

        // Store Purchase copy — available to the scoped store user.
        _vm.PrintPurchaseRequested += purchase =>
            new PurchaseInvoicePrintWindow(purchase, autoPrint: false, reportPreview: true, template: PrintTemplateSettings.FranchisePurchase, docKey: POS.Client.Constants.PrintDocKeys.FranchisePurchase)
            {
                Owner = Window.GetWindow(this)
            }.ShowDialog();

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }
}
