using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class StaffSalaryView : UserControl
{
    private readonly StaffSalaryViewModel _viewModel;

    public StaffSalaryView(StaffSalaryViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    private void OpenRowMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
