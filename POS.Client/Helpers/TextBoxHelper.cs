using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace POS.Client.Helpers;

/// <summary>
/// Reusable attached behaviours for <see cref="TextBox"/> — keeps grid / form
/// numeric cells fast to edit without per-view code-behind.
/// </summary>
public static class TextBoxHelper
{
    // ── SelectAllOnFocus ────────────────────────────────────────────────────
    // When the box gains focus (keyboard or first mouse click) its whole content
    // is selected, so the user types straight over the old value.
    public static readonly DependencyProperty SelectAllOnFocusProperty =
        DependencyProperty.RegisterAttached(
            "SelectAllOnFocus", typeof(bool), typeof(TextBoxHelper),
            new PropertyMetadata(false, OnSelectAllOnFocusChanged));

    public static bool GetSelectAllOnFocus(DependencyObject obj) => (bool)obj.GetValue(SelectAllOnFocusProperty);
    public static void SetSelectAllOnFocus(DependencyObject obj, bool value) => obj.SetValue(SelectAllOnFocusProperty, value);

    private static void OnSelectAllOnFocusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox tb) return;

        if (e.NewValue is true)
        {
            tb.GotKeyboardFocus            += SelectAll;
            tb.PreviewMouseLeftButtonDown  += FocusAndSelectOnClick;
        }
        else
        {
            tb.GotKeyboardFocus            -= SelectAll;
            tb.PreviewMouseLeftButtonDown  -= FocusAndSelectOnClick;
        }
    }

    private static void SelectAll(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) tb.SelectAll();
    }

    private static void FocusAndSelectOnClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox tb || tb.IsKeyboardFocusWithin) return;
        e.Handled = true;               // swallow the click that would place the caret

        // Keep the owning grid row selected even though we ate the click.
        for (DependencyObject? p = tb; p is not null; p = VisualTreeHelper.GetParent(p))
        {
            if (p is DataGridRow row) { row.IsSelected = true; break; }
        }

        tb.Focus();
        tb.SelectAll();
    }

    // ── DigitsOnly ─────────────────────────────────────────────────────────
    // Rejects any keystroke / paste that would make the text a non-numeric
    // value (digits and a single decimal point only).
    public static readonly DependencyProperty DigitsOnlyProperty =
        DependencyProperty.RegisterAttached(
            "DigitsOnly", typeof(bool), typeof(TextBoxHelper),
            new PropertyMetadata(false, OnDigitsOnlyChanged));

    public static bool GetDigitsOnly(DependencyObject obj) => (bool)obj.GetValue(DigitsOnlyProperty);
    public static void SetDigitsOnly(DependencyObject obj, bool value) => obj.SetValue(DigitsOnlyProperty, value);

    private static void OnDigitsOnlyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox tb) return;

        if (e.NewValue is true)
        {
            tb.PreviewTextInput += BlockNonNumeric;
            DataObject.AddPastingHandler(tb, BlockNonNumericPaste);
        }
        else
        {
            tb.PreviewTextInput -= BlockNonNumeric;
            DataObject.RemovePastingHandler(tb, BlockNonNumericPaste);
        }
    }

    private static bool IsNumeric(string proposed)
        => decimal.TryParse(proposed, out _);

    private static string Proposed(TextBox tb, string incoming)
    {
        var text = tb.Text;
        var start = tb.SelectionStart;
        var len = tb.SelectionLength;
        return text.Substring(0, start) + incoming + text.Substring(start + len);
    }

    private static void BlockNonNumeric(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;
        var proposed = Proposed(tb, e.Text);
        if (proposed is "" or ".") return;          // allow while still typing
        e.Handled = !IsNumeric(proposed);
    }

    private static void BlockNonNumericPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox tb) { e.CancelCommand(); return; }
        if (!e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText))
        {
            e.CancelCommand();
            return;
        }
        var pasted = (string)e.SourceDataObject.GetData(DataFormats.UnicodeText);
        if (!IsNumeric(Proposed(tb, pasted))) e.CancelCommand();
    }
}
