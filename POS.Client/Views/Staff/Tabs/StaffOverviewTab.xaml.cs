using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff.Tabs;

public partial class StaffOverviewTab : UserControl
{
    public StaffOverviewTab() => InitializeComponent();

    /// <summary>A menu of actions for one person ("..." button, right click and the panel's "More").</summary>
    public static ContextMenu BuildMenu(IEnumerable<StaffActionItem> actions, ICommand run)
    {
        var menu = new ContextMenu { FontFamily = new FontFamily("Segoe UI") };
        foreach (var action in actions)
            menu.Items.Add(new MenuItem { Header = action.Label, Command = run, CommandParameter = action });
        return menu;
    }

    private void Open(StaffListItem item, UIElement target, PlacementMode placement)
    {
        if (DataContext is not StaffOverviewTabViewModel viewModel || item.Actions.Count == 0) return;
        viewModel.SelectedItem = item;
        var menu = BuildMenu(item.Actions, viewModel.RunActionCommand);
        menu.PlacementTarget = target;
        menu.Placement = placement;
        menu.IsOpen = true;
    }

    private void More_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: StaffListItem item } button) Open(item, button, PlacementMode.Bottom);
    }

    private void Grid_RightClick(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        while (source is not null and not DataGridRow)
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        if (source is not DataGridRow { Item: StaffListItem item } row) return;
        e.Handled = true;
        Open(item, row, PlacementMode.MousePoint);
    }
}
