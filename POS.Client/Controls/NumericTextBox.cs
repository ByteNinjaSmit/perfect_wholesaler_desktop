using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace POS.Client.Controls;

public class NumericTextBox : TextBox
{
    public static readonly DependencyProperty AllowDecimalProperty =
        DependencyProperty.Register(nameof(AllowDecimal), typeof(bool), typeof(NumericTextBox), new PropertyMetadata(true));

    public bool AllowDecimal
    {
        get => (bool)GetValue(AllowDecimalProperty);
        set => SetValue(AllowDecimalProperty, value);
    }

    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        var text = Text.Remove(SelectionStart, SelectionLength) + e.Text;
        e.Handled = !IsValidInput(text);
        base.OnPreviewTextInput(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Space) e.Handled = true;
        base.OnPreviewKeyDown(e);
    }

    protected override void OnGotFocus(RoutedEventArgs e)
    {
        SelectAll();
        base.OnGotFocus(e);
    }

    private bool IsValidInput(string text)
    {
        if (AllowDecimal)
            return decimal.TryParse(text, out _) || text == "-" || text == ".";
        return int.TryParse(text, out _) || text == "-";
    }
}
