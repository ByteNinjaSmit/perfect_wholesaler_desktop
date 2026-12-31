using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.ViewModels.Reports;
using POS.Client.Views.Common.BillDetail;

namespace POS.Client.Views.Reports;

/// <summary>Code-behind only opens the windows the view model asks for.</summary>
public partial class PartyStatementView : UserControl
{
    private readonly PartyStatementViewModel _vm;

    public PartyStatementView(PartyStatementViewModel vm, IMessageDialogService? messages = null)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.SettleRequested += settlement =>
        {
            var settled = false;
            settlement.Settled += () => settled = true;
            new Common.SettlementWindow(settlement, _vm.SettleButtonText) { Owner = Window.GetWindow(this) }.ShowDialog();
            if (settled) _ = _vm.RefreshAsync();
        };

        // Review the statement first; the preview's Print button does the printing.
        _vm.PrintPreviewRequested += job =>
            new Common.PrintPreviewWindow(job) { Owner = Window.GetWindow(this) }.ShowDialog();

        _vm.BillViewRequested += OpenBill;

        if (messages != null)
            _vm.MessageRequested += to =>
                messages.Show(new[] { new MessageRecipient { Name = to.Name, Mobile = to.Mobile, Due = to.Due } });

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F5) return;
            _vm.RefreshCommand.Execute(null);
            e.Handled = true;
        };

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }

    private void OpenBill(LedgerBillRequest request)
    {
        var owner = Window.GetWindow(this);
        switch (request)
        {
            case SaleBillRequest sale:
                new SaleViewWindow(sale.Sale) { Owner = owner }.ShowDialog();
                break;
            case PurchaseBillRequest purchase:
                new PurchaseViewWindow(purchase.Purchase) { Owner = owner }.ShowDialog();
                break;
            case ReturnBillRequest returned:
                BillDetailWindow.ShowModal(returned.Document, owner);
                break;
        }
    }

    // Esc empties a search before it closes anything.
    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || SearchBox.Text.Length == 0) return;
        SearchBox.Clear();
        e.Handled = true;
    }

    private void OnOpenPaymentReminders(object sender, RoutedEventArgs e)
    {
        if (_vm.CanOpenReminderList) Parties.PaymentReminderWindow.ShowFor(this);
    }
}
