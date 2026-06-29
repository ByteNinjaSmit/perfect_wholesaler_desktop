using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Cash;

public partial class CashExchangeView : UserControl
{
    private readonly CashExchangeViewModel _viewModel;

    public CashExchangeView(CashExchangeViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }
}
