using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class StaffListView : UserControl
{
    private readonly StaffListViewModel _viewModel;

    public StaffListView(StaffListViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
        _viewModel.ViewRequested += OnViewRequested;
    }

    private void OnViewRequested(Models.Staff staff)
    {
        var window = App.ServiceProvider?.GetService(typeof(ViewModels.StaffViewViewModel)) as ViewModels.StaffViewViewModel;
        if (window == null) return;
        new StaffViewWindow(window, staff) { Owner = Window.GetWindow(this) ?? Application.Current.MainWindow }.ShowDialog();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F2)
        {
            _viewModel.SaveCommand.Execute(null);
            e.Handled = true;
        }
    }
}
