using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Settings;

public partial class StoreSettingsView : UserControl
{
    private readonly StoreSettingsViewModel _viewModel;

    public StoreSettingsView(StoreSettingsViewModel viewModel)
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
            // A typed date is only committed when its box loses focus.
            if (Keyboard.FocusedElement is DatePickerTextBox date) date.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            _viewModel.SaveCommand.Execute(null);
            e.Handled = true;
        }
    }
}
