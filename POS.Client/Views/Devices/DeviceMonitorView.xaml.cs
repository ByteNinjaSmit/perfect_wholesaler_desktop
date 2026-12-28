using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using POS.Client.Constants;
using POS.Client.ViewModels.Devices;

namespace POS.Client.Views.Devices;

/// <summary>Refreshes while it is on screen; F5 refreshes now, Ctrl+F goes to the search box.</summary>
public partial class DeviceMonitorView : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = DeviceMonitorConstants.ScreenRefreshInterval };

    public DeviceMonitorView(DeviceMonitorViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _timer.Tick += (_, _) => viewModel.RefreshCommand.Execute(null);
        Loaded += (_, _) =>
        {
            _timer.Start();
            DevicesGrid.Focus();
            viewModel.RefreshCommand.Execute(null);
        };
        Unloaded += (_, _) => _timer.Stop();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F5) viewModel.RefreshCommand.Execute(null);
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) SearchBox.Focus();
            else return;
            e.Handled = true;
        };
    }

    /// <summary>True while the screen is refreshing itself.</summary>
    public bool IsAutoRefreshing => _timer.IsEnabled;
}
