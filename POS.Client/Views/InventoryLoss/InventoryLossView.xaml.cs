using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.InventoryLoss;

public partial class InventoryLossView : UserControl
{
    private readonly InventoryLossViewModel _viewModel;

    public InventoryLossView(InventoryLossViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitCommand.ExecuteAsync(null);
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e) => _viewModel.ViewLossCommand.Execute(null);
}
