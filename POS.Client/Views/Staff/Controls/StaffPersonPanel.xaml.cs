using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using POS.Client.ViewModels.Staffing;
using POS.Client.Views.Staff.Tabs;

namespace POS.Client.Views.Staff.Controls;

public partial class StaffPersonPanel : UserControl
{
    public StaffPersonPanel() => InitializeComponent();

    /// <summary>The less used actions; like the buttons, they run on the tab that hosts the panel.</summary>
    private void More_Click(object sender, RoutedEventArgs e)
    {
        DependencyObject? host = this;
        while (host is not null and not StaffOverviewTab) host = VisualTreeHelper.GetParent(host);
        if (host is not StaffOverviewTab { DataContext: StaffOverviewTabViewModel tab }
            || DataContext is not StaffPersonPanelViewModel { Item: { } item }) return;

        var menu = StaffOverviewTab.BuildMenu(item.OtherActions, tab.RunActionCommand);
        menu.PlacementTarget = (UIElement)sender;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
