using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace POS.Client.Helpers;

/// <summary>
/// Sizes the columns of every data grid of the app to their text and the room there is
/// (see <see cref="DataGridFitSession"/>). No screen has to ask for it.
/// </summary>
public static class DataGridFitter
{
    private static readonly ConditionalWeakTable<DataGrid, DataGridFitSession> Sessions = new();
    private static bool _attached;

    /// <summary>
    /// Marks the item list of a billing screen. Such a grid is treated as an editable one even when it is read-only:
    /// rows keep their height and columns do not move as items are added. Grids that are not read-only need no mark.
    /// </summary>
    public static readonly DependencyProperty IsBillingGridProperty =
        DependencyProperty.RegisterAttached("IsBillingGrid", typeof(bool), typeof(DataGridFitter), new PropertyMetadata(false));

    public static bool GetIsBillingGrid(DataGrid grid) => (bool)grid.GetValue(IsBillingGridProperty);
    public static void SetIsBillingGrid(DataGrid grid, bool value) => grid.SetValue(IsBillingGridProperty, value);

    /// <summary>True for a grid whose columns follow its content: read-only and not a billing item list.</summary>
    internal static bool FollowsContent(DataGrid grid) => grid.IsReadOnly && !GetIsBillingGrid(grid);

    /// <summary>Hooks every grid the app shows from now on. Safe to call more than once.</summary>
    public static void Attach()
    {
        if (_attached) return;
        _attached = true;

        EventManager.RegisterClassHandler(typeof(DataGrid), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => SessionOf((DataGrid)sender).Changed()));
        EventManager.RegisterClassHandler(typeof(DataGrid), FrameworkElement.SizeChangedEvent,
            new SizeChangedEventHandler(OnSizeChanged));
        EventManager.RegisterClassHandler(typeof(DataGrid), ScrollViewer.ScrollChangedEvent,
            new ScrollChangedEventHandler(OnScrollChanged));
        EventManager.RegisterClassHandler(typeof(TextBlock), UIElement.MouseEnterEvent,
            new MouseEventHandler((sender, _) => DataGridLook.UpdateCutTextToolTip((TextBlock)sender)));
    }

    private static DataGridFitSession SessionOf(DataGrid grid) => Sessions.GetValue(grid, g => new DataGridFitSession(g));

    private static void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged) SessionOf((DataGrid)sender).Changed();
    }

    // A vertical scroll bar appearing or going changes the room. Editable grids ignore it: typed rows bring it.
    private static void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        var grid = (DataGrid)sender;
        if (e.ViewportWidthChange == 0 || !FollowsContent(grid) || !Sessions.TryGetValue(grid, out var session)) return;
        if (ReferenceEquals(e.OriginalSource, session.Viewer)) session.Schedule();
    }
}
