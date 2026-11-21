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

    public static readonly DependencyProperty AllowNegativeProperty =
        DependencyProperty.Register(nameof(AllowNegative), typeof(bool), typeof(NumericTextBox), new PropertyMetadata(true));

    /// <summary>When false, a minus sign is rejected (counts, quantities, amounts that cannot be negative).</summary>
    public bool AllowNegative
    {
        get => (bool)GetValue(AllowNegativeProperty);
        set => SetValue(AllowNegativeProperty, value);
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
        if (!AllowNegative && text.Contains('-')) return false;
        if (AllowDecimal)
            return decimal.TryParse(text, out _) || text == "-" || text == ".";
        return int.TryParse(text, out _) || text == "-";
    }
}
