using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Common;

/// <summary>
/// Export dropdown (Excel / PDF / Choose fields). Holds no logic: the commands live on the
/// screen's view model (<c>IExportableList</c> base classes).
/// </summary>
public partial class ExportMenuButton : UserControl
{
    public ExportMenuButton() => InitializeComponent();

    private void OnTriggerClick(object sender, RoutedEventArgs e)
    {
        var menu = Trigger.ContextMenu;
        if (menu == null) return;
        menu.PlacementTarget = Trigger;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
