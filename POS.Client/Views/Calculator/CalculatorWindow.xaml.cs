using System.Windows;
using System.Windows.Input;
using POS.Client.ViewModels;

namespace POS.Client.Views.Calculator;

/// <summary>
/// Modal Smart Calculator. Wiring only: keyboard events are forwarded to
/// <see cref="CalculatorViewModel"/>, which owns every decision.
/// </summary>
public partial class CalculatorWindow : Window
{
    private readonly CalculatorViewModel _viewModel;

    public CalculatorWindow(CalculatorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.CloseRequested += Close;
        Closed += (_, _) => viewModel.CloseRequested -= Close;
        Loaded += (_, _) => Focus();

        PreviewTextInput += OnPreviewTextInput;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    // Typed characters drive the keypad only on the calculator tab; the helper tab keeps normal typing.
    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (_viewModel.IsGeneralTabSelected && _viewModel.PressText(e.Text))
            e.Handled = true;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                _viewModel.HandleEscape();
                e.Handled = true;
                break;
            case Key.Enter when _viewModel.IsGeneralTabSelected:
                _viewModel.EvaluateCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Back when _viewModel.IsGeneralTabSelected:
                _viewModel.BackspaceCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Delete when _viewModel.IsGeneralTabSelected:
                _viewModel.ClearEntryCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }
}
