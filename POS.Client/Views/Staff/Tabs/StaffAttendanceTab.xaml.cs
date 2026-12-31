using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using POS.Client.Constants;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff.Tabs;

/// <summary>Attendance tab. The hub sets the DataContext; today's board refreshes itself while on screen.</summary>
public partial class StaffAttendanceTab : UserControl
{
    private readonly DispatcherTimer _refresh = new() { Interval = StaffAttendanceConstants.AutoRefreshInterval };

    public StaffAttendanceTab()
    {
        InitializeComponent();
        _refresh.Tick += async (_, _) =>
        {
            if (IsVisible && DataContext is StaffAttendanceTabViewModel vm) await vm.AutoRefreshAsync();
        };
        // A tab that is not the selected one is not visible: no calls from behind.
        IsVisibleChanged += (_, _) => Toggle(IsVisible);
        Unloaded += (_, _) => Toggle(false);
        KeyDown += async (_, e) =>
        {
            if (e.Key != Key.F5 || DataContext is not StaffAttendanceTabViewModel vm) return;
            e.Handled = true;
            await vm.RefreshAsync();
        };
    }

    private void Toggle(bool on)
    {
        if (on) _refresh.Start();
        else _refresh.Stop();
    }
}
