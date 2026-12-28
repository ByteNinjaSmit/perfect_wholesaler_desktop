using System.Windows;
using System.Windows.Controls;
using POS.Client.Models;
using POS.Client.ViewModels;
using POS.Client.Views.Common;
using POS.Client.Views.Settings;

namespace POS.Client.Views.Cash;

public partial class CashExchangeView : UserControl
{
    public CashExchangeView(CashExchangeViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.ShowForm = form => ExchangeWindow.Open(Window.GetWindow(this), form);
        viewModel.AskCancelReason = AskCancelReason;
        // Double-click / Enter on a row: read-only details window.
        viewModel.DetailsRequested += details => RecordDetailsWindow.Open(Window.GetWindow(this), details);
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }

    private string? AskCancelReason(CashExchange exchange)
    {
        var dialog = new TextInputDialog(
            "Cancel exchange", $"Why is this ₹{exchange.Amount:N2} exchange being cancelled?")
        {
            Owner = Window.GetWindow(this),
        };
        return dialog.ShowDialog() == true ? dialog.Value : null;
    }
}
