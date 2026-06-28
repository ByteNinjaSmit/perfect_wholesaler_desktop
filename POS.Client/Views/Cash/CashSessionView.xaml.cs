using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Cash;

public partial class CashSessionView : UserControl
{
    private readonly CashSessionViewModel _viewModel;

    public CashSessionView(CashSessionViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }
}
