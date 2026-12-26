using System.Windows;
using System.Windows.Controls;
using POS.Client.ViewModels;
using POS.Client.Views.Settings;

namespace POS.Client.Views.Cash;

public partial class CashBankView : UserControl
{
    private readonly CashBankViewModel _viewModel;

    public CashBankView(CashBankViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        // Double-click / Enter on a row: read-only details window.
        viewModel.DetailsRequested += details => RecordDetailsWindow.Open(Window.GetWindow(this), details);
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }
}
