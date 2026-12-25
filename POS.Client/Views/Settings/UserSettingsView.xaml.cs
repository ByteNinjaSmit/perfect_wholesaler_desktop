using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Settings;

public partial class UserSettingsView : UserControl
{
    private readonly UserSettingsViewModel _viewModel;

    public UserSettingsView(UserSettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        // Double-click / Enter on a row: read-only details window.
        viewModel.DetailsRequested += details => RecordDetailsWindow.Open(Window.GetWindow(this), details);
        Loaded += async (_, _) => await _viewModel.InitCommand.ExecuteAsync(null);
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
