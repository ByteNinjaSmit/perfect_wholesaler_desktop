using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using POS.Client.Services;
using POS.Client.ViewModels;

namespace POS.Client.Views.Cash;

/// <summary>Change how one saved bill was paid. All logic is in the view-model and the editor.</summary>
public partial class PaymentCorrectionWindow : Window
{
    private readonly PaymentCorrectionEditViewModel _viewModel;

    public PaymentCorrectionWindow(PaymentCorrectionEditViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        viewModel.Saved += (_, _) => Close();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.LoadCommand.ExecuteAsync(null);
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += OnClosing;
    }

    /// <summary>Shows the window; true when the lists behind it must be re-read.</summary>
    public static bool Open(Window? owner, PaymentCorrectionEditViewModel viewModel)
    {
        new PaymentCorrectionWindow(viewModel) { Owner = owner }.ShowDialog();
        return viewModel.ListIsStale;
    }

    private void AmountBox_GotFocus(object sender, RoutedEventArgs e) => _viewModel.Editor?.BeginEdit();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !IsInOpenList(e.OriginalSource))
        {
            e.Handled = true;
            Close();
        }
        else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            if (_viewModel.SaveCommand.CanExecute(null)) _viewModel.SaveCommand.Execute(null);
        }
    }

    // Esc on an open account list only closes the list.
    private static bool IsInOpenList(object source) =>
        source is ComboBoxItem || source is ComboBox { IsDropDownOpen: true };

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.IsSaving
            || (_viewModel.HasUnsavedChanges && !DialogService.Confirm("Close without saving your changes?", Title)))
            e.Cancel = true;
    }
}
