using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff;

public partial class StaffFormWindow : Window
{
    private readonly StaffFormViewModel _viewModel;

    public StaffFormWindow(StaffFormViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _viewModel.Completed += () => DialogResult = true;
        Loaded += async (_, _) =>
        {
            NameBox.Focus();
            await _viewModel.InitCommand.ExecuteAsync(null);
        };
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.F2) return;
        _viewModel.SaveCommand.Execute(null);
        e.Handled = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Closing mid-save would hide whether the person was saved.
        e.Cancel = _viewModel.IsBusy && !_viewModel.Saved;
        base.OnClosing(e);
    }
}
