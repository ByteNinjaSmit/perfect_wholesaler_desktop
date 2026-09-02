using System.Windows.Controls;
using POS.Client.ViewModels;

namespace POS.Client.Views.Settings;

public partial class FinancialYearView : UserControl
{
    private readonly FinancialYearViewModel _viewModel;

    public FinancialYearView(FinancialYearViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }
}
