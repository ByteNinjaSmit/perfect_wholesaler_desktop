using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class StaffAttendanceView : UserControl
{
    private static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromSeconds(60);

    private readonly StaffAttendanceViewModel _viewModel;
    private readonly DispatcherTimer _refreshTimer;

    public StaffAttendanceView(StaffAttendanceViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        _refreshTimer = new DispatcherTimer { Interval = AutoRefreshInterval };
        _refreshTimer.Tick += async (_, _) => { if (IsVisible) await _viewModel.AutoRefreshAsync(); };
        Loaded += async (_, _) =>
        {
            _refreshTimer.Start();
            FocusSearch();
            await _viewModel.InitCommand.ExecuteAsync(null);
            FocusSearch();
        };
        Unloaded += (_, _) => _refreshTimer.Stop();
        _viewModel.MonthViewRequested += OnMonthViewRequested;
    }

    // Deferred: the tab content is not focusable until layout has run.
    private void FocusSearch() =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (SearchBox.IsVisible) Keyboard.Focus(SearchBox); });

    private async void OnMonthViewRequested(StaffAttendanceMonthViewModel monthViewModel)
    {
        var owner = Window.GetWindow(this) ?? Application.Current.MainWindow;
        new StaffAttendanceMonthWindow(monthViewModel) { Owner = owner }.ShowDialog();
        if (monthViewModel.Changed) await _viewModel.ReloadHistoryAsync();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F5)
        {
            _viewModel.RefreshBoardCommand.Execute(null);
            e.Handled = true;
        }
    }
}
