using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels.Reports;

namespace POS.Client.Views.Reports;

public partial class PartyStatementView : UserControl
{
    private readonly PartyStatementViewModel _vm;

    public PartyStatementView(PartyStatementViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        _vm.SettleRequested += settlement =>
        {
            var settled = false;
            settlement.Settled += () => settled = true;
            var title = _vm.Statement.Party.Type == Constants.PartyStatementConstants.KindSupplier
                ? "Pay Supplier" : "Receive Payment";
            new Common.SettlementWindow(settlement, title) { Owner = Window.GetWindow(this) }.ShowDialog();
            if (settled) _ = _vm.RefreshAfterSettlementAsync();
        };

        // Review the statement first; the preview's Print button does the printing.
        _vm.PrintPreviewRequested += job =>
            new Common.PrintPreviewWindow(job) { Owner = Window.GetWindow(this) }.ShowDialog();

        Loaded += async (_, _) =>
        {
            if (_vm.InitCommand.CanExecute(null))
                await _vm.InitCommand.ExecuteAsync(null);
        };
    }

    private void OnOpenPaymentReminders(object sender, RoutedEventArgs e)
    {
        if (_vm.CanSendReminders) Parties.PaymentReminderWindow.ShowFor(this);
    }
}
