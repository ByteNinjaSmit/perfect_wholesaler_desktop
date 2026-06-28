using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Cash;

public partial class CashBankView : UserControl
{
    private readonly CashBankViewModel _viewModel;

    public CashBankView(CashBankViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }
}
