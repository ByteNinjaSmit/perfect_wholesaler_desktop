using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

/// <summary>Salary tab of the Staff screen.</summary>
public partial class StaffSalaryView : UserControl
{
    public StaffSalaryView(StaffSalaryViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OpenRowMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button) return;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
