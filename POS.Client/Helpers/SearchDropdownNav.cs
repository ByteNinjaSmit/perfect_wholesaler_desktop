using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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

    public static void Attach(TextBox box, ListBox list)
    {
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

    /// <summary>Re-selects the highlighted row as a real pick so the view's own handler adds it.</summary>
    private static void Pick(ListBox list, object item)
    {
        Highlight(list, -1);
        list.SelectedItem = item;
    }
}
