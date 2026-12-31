using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels.Staffing;

namespace POS.Client.Views.Staff;

public partial class IncentiveWindow : Window
{
    private readonly IncentiveEditViewModel _viewModel;

    public IncentiveWindow(IncentiveEditViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        _viewModel.Completed += () => DialogResult = true;
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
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
        e.Cancel = _viewModel.IsBusy && !_viewModel.Saved;
        base.OnClosing(e);
    }
}
