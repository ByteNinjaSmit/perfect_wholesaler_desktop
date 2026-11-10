using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.BranchRequests;

public partial class BranchRequestView : UserControl
{
    private readonly BranchRequestViewModel _viewModel;

    public BranchRequestView(BranchRequestViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e) => _viewModel.OpenRequestCommand.Execute(null);
}
