using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace POS.Client.Helpers;

/// <summary>
/// Keyboard navigation for a search box + results dropdown (ListBox in a Popup):
/// ↑ / ↓ move the highlight while typing focus stays in the box, Enter picks the highlighted row.
/// The dropdowns pick on <c>SelectionChanged</c> (mouse click); their handlers must start with
/// <c>if (SearchDropdownNav.IsNavigating(list)) return;</c> so highlighting does not pick.
/// Enter with nothing highlighted keeps the box's own Enter behaviour (top hit / barcode).
/// </summary>
public static class SearchDropdownNav
{
    private static readonly DependencyProperty NavigatingProperty =
        DependencyProperty.RegisterAttached("Navigating", typeof(bool), typeof(SearchDropdownNav));

    /// <summary>True while the highlight is being moved by the keyboard (not a pick).</summary>
    public static bool IsNavigating(ListBox list) => (bool)list.GetValue(NavigatingProperty);

    private static readonly Brush HighlightBrush = Frozen(0xC5, 0xCA, 0xE9);
    private static readonly Brush HoverBrush     = Frozen(0xE8, 0xEA, 0xF6);

    public static void Attach(TextBox box, ListBox list)
    {
        list.ItemContainerStyle = WithVisibleHighlight(list.ItemContainerStyle);
        box.PreviewKeyDown += (_, e) => OnKey(list, e);
        // New results arrive → no stale highlight.
        box.TextChanged += (_, _) => Highlight(list, -1);
    }

    private static void OnKey(ListBox list, KeyEventArgs e)
    {
        if (!list.IsVisible || list.Items.Count == 0) return;

        switch (e.Key)
        {
            case Key.Down:
                Highlight(list, Math.Min(list.SelectedIndex + 1, list.Items.Count - 1));
                e.Handled = true;
                break;
            case Key.Up:
                Highlight(list, Math.Max(list.SelectedIndex - 1, 0));
                e.Handled = true;
                break;
            case Key.Enter or Key.Return when list.SelectedItem is { } item:
                e.Handled = true;
                Pick(list, item);
                break;
        }
    }

    private static void Highlight(ListBox list, int index)
    {
        list.SetValue(NavigatingProperty, true);
        try
        {
            list.SelectedIndex = index;
            if (index >= 0) list.ScrollIntoView(list.Items[index]);
        }
        finally { list.SetValue(NavigatingProperty, false); }
    }

    /// <summary>
    /// The default item template paints an unfocused selection faint gray (focus stays in the
    /// search box), so keyboard highlight is near-invisible. Use a plain template whose
    /// selected / hover colours always show.
    /// </summary>
    private static Style WithVisibleHighlight(Style? baseStyle)
    {
        var border = new FrameworkElementFactory(typeof(Border), "Bd");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,
            new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        border.AppendChild(presenter);

        var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, HoverBrush, "Bd"));
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, HighlightBrush, "Bd"));
        template.Triggers.Add(hover);
        template.Triggers.Add(selected); // after hover: the highlight wins

        var style = new Style(typeof(ListBoxItem), baseStyle);
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>Re-selects the highlighted row as a real pick so the view's own handler adds it.</summary>
    private static void Pick(ListBox list, object item)
    {
        Highlight(list, -1);
        list.SelectedItem = item;
    }
}
