using System.ComponentModel;
using System.Windows;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff;

public partial class StaffPayWindow : Window
{
    private readonly StaffPayViewModel _viewModel;
    private bool _done;

    public StaffPayWindow(StaffPayViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _viewModel.Completed += () =>
        {
            _done = true;
            Close();
        };
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Closing mid-save would hide whether the money left the account.
        e.Cancel = _viewModel.IsBusy && !_done;
        base.OnClosing(e);
    }
}
