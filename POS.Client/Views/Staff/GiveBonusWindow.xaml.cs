using System.ComponentModel;
using System.Windows;
using POS.Client.ViewModels;

namespace POS.Client.Views.Staff;

public partial class GiveBonusWindow : Window
{
    private readonly GiveBonusViewModel _viewModel;

    public GiveBonusWindow(GiveBonusViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _viewModel.Saved += Close;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Closing mid-save would hide whether the money left the account.
        e.Cancel = _viewModel.IsBusy && !_viewModel.IsSaved;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Saved -= Close;
        base.OnClosed(e);
    }
}
