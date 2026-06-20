using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class CashAdvanceView : UserControl
{
    private readonly CashAdvanceViewModel _viewModel;

    public CashAdvanceView(CashAdvanceViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }
}
