using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff;

public partial class GiveAdvanceWindow : Window
{
    private readonly GiveAdvanceViewModel _viewModel;

    public GiveAdvanceWindow(GiveAdvanceViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _viewModel.Saved += OnSaved;
        Loaded += async (_, _) =>
        {
            AmountBox.Focus();
            await _viewModel.LoadAccountsAsync();
        };
    }

    // True from ShowDialog tells the caller to refresh.
    private void OnSaved() => DialogResult = true;

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.F2) return;
        _viewModel.SaveCommand.Execute(null);
        e.Handled = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Closing mid-save would hide whether the money left the account.
        e.Cancel = _viewModel.IsBusy && !_viewModel.IsSaved;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Saved -= OnSaved;
        base.OnClosed(e);
    }
}
