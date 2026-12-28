using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Cash;

/// <summary>
/// Log a cash ↔ online exchange (gave cash / received online, or vice versa).
/// Super admin picks the store; store users are pinned to their own store.
/// </summary>
public partial class ExchangeWindow : Window
{
    private readonly ExchangeFormViewModel _viewModel;
    private bool _saved;

    public ExchangeWindow(ExchangeFormViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.Saved += (_, _) => { _saved = true; Close(); };
        Loaded += async (_, _) =>
        {
            AmountBox.Focus();
            await viewModel.LoadCommand.ExecuteAsync(null);
        };
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += OnClosing;
    }

    /// <summary>Shows the window; true when an exchange was saved.</summary>
    public static bool Open(Window? owner, ExchangeFormViewModel viewModel)
    {
        var window = new ExchangeWindow(viewModel) { Owner = owner };
        window.ShowDialog();
        return window._saved;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.S || Keyboard.Modifiers != ModifierKeys.Control) return;
        e.Handled = true;
        if (_viewModel.SaveCommand.CanExecute(null)) _viewModel.SaveCommand.Execute(null);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    // Closing while the server is still saving would hide the outcome.
    private void OnClosing(object? sender, CancelEventArgs e) => e.Cancel = _viewModel.IsSaving;
}
