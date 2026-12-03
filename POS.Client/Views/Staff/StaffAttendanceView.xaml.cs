using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class StaffAttendanceView : UserControl
{
    private readonly StaffAttendanceViewModel _viewModel;

    public StaffAttendanceView(StaffAttendanceViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
        _viewModel.MonthViewRequested += OnMonthViewRequested;
    }

    private void OnMonthViewRequested(StaffAttendanceMonthViewModel monthViewModel)
    {
        var owner = Window.GetWindow(this) ?? Application.Current.MainWindow;
        new StaffAttendanceMonthWindow(monthViewModel) { Owner = owner }.ShowDialog();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F2)
        {
            _viewModel.MarkCommand.Execute(null);
            e.Handled = true;
        }
    }
}
