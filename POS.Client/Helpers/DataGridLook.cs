using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>
/// The look a fitted grid gets on top of whatever its screen styled: wrapping headers that line up with their cells
/// and, on read-only grids, rows that grow with wrapped text and centred cells. Editable (billing) grids keep their
/// row height and show cut text with an ellipsis and a tooltip.
/// </summary>
public static class DataGridLook
{
    // Set on a text block whose tooltip was put there by UpdateCutTextToolTip.
    private static readonly DependencyProperty CutToolTipProperty =
        DependencyProperty.RegisterAttached("CutToolTip", typeof(bool), typeof(DataGridLook), new PropertyMetadata(false));

    public static void PrepareRows(DataGrid grid)
    {
        if (double.IsNaN(grid.RowHeight)) return;
        grid.MinRowHeight = Math.Max(grid.MinRowHeight, grid.RowHeight);
        grid.RowHeight = double.NaN;
    }

    public static void PrepareCells(DataGrid grid, IEnumerable<DataGridColumn> columns)
    {
        if (grid.TryFindResource(DataGridFitConstants.CellTemplateKey) is not ControlTemplate template) return;
        var gridStyle = grid.CellStyle ?? ImplicitStyle(grid, typeof(DataGridCell));
        if (!Sets(gridStyle, Control.TemplateProperty)) grid.CellStyle = Centred(gridStyle, template);

        foreach (var column in columns)
        {
            if (column.ReadLocalValue(DataGridColumn.CellStyleProperty) is Style own && !Sets(own, Control.TemplateProperty))
                column.CellStyle = Centred(own, template);
        }
    }

    private static Style Centred(Style? basedOn, ControlTemplate template)
    {
        var style = new Style(typeof(DataGridCell), basedOn);
        if (!Sets(basedOn, Control.PaddingProperty))
        {
            var side = DataGridFitConstants.CellSidePadding;
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(side, 0, side, 0)));
        }
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }

    /// <summary>Read-only text wraps so all of it can be read; amounts and editable grids trim with an ellipsis.</summary>
    public static void PrepareText(DataGridTextColumn column, bool readOnly)
    {
        var basedOn = column.ElementStyle;
        var wrap = readOnly && AlignmentOf(column) != HorizontalAlignment.Right
                   && !Sets(basedOn, TextBlock.TextWrappingProperty);
        if (!wrap && (Sets(basedOn, TextBlock.TextWrappingProperty) || Sets(basedOn, TextBlock.TextTrimmingProperty)))
            return;

        var style = new Style(typeof(TextBlock), basedOn);
        if (wrap) style.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,
            wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis));
        column.ElementStyle = style;
    }

    /// <summary>Where a text column's style puts its values.</summary>
    public static HorizontalAlignment AlignmentOf(DataGridTextColumn column)
    {
        var horizontal = Value(column.ElementStyle, FrameworkElement.HorizontalAlignmentProperty);
        var text = Value(column.ElementStyle, TextBlock.TextAlignmentProperty);
        if (horizontal is HorizontalAlignment.Right || text is TextAlignment.Right) return HorizontalAlignment.Right;
        if (horizontal is HorizontalAlignment.Center || text is TextAlignment.Center) return HorizontalAlignment.Center;
        return HorizontalAlignment.Left;
    }

    /// <summary>The header style a column was given itself; the property would also return the grid's.</summary>
    public static Style? OwnHeaderStyle(DataGridColumn column) =>
        column.ReadLocalValue(DataGridColumn.HeaderStyleProperty) as Style;

    /// <summary>
    /// Wraps a text header at words and, when <paramref name="alignment"/> is given, lines it up with its cells.
    /// Derived from <paramref name="own"/>, the column's designed header style, whose alignment is kept.
    /// </summary>
    public static void PrepareHeader(DataGrid grid, DataGridColumn column, Style? own, HorizontalAlignment? alignment)
    {
        var basedOn = own ?? grid.ColumnHeaderStyle ?? ImplicitStyle(grid, typeof(DataGridColumnHeader));
        var style = new Style(typeof(DataGridColumnHeader), basedOn);

        if (column.Header is string && grid.TryFindResource(DataGridFitConstants.HeaderTextTemplateKey) is DataTemplate wrap
            && !Sets(basedOn, ContentControl.ContentTemplateProperty))
        {
            style.Setters.Add(new Setter(ContentControl.ContentTemplateProperty, wrap));
            if (Value(basedOn, FrameworkElement.HeightProperty) is double height && !double.IsNaN(height))
            {
                style.Setters.Add(new Setter(FrameworkElement.HeightProperty, double.NaN));
                style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, height));
            }
        }
        if (alignment is { } side && !Sets(own, Control.HorizontalContentAlignmentProperty))
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, side));

        if (style.Setters.Count > 0) column.HeaderStyle = style;
    }

    /// <summary>Gives a trimmed text in a grid cell a tooltip with the whole text, only while it is really cut.</summary>
    public static void UpdateCutTextToolTip(TextBlock text)
    {
        if (text.TextTrimming == TextTrimming.None || !InCell(text)) return;
        var ours = (bool)text.GetValue(CutToolTipProperty);
        // A tooltip the screen gave the text is left as it is.
        if (!ours && DependencyPropertyHelper.GetValueSource(text, FrameworkElement.ToolTipProperty).BaseValueSource
            != BaseValueSource.Default) return;

        var value = DataGridColumnMeasurer.TextOf(text);
        var room = text.ActualWidth - text.Padding.Left - text.Padding.Right;
        if (DataGridColumnMeasurer.TextWidth(text, value) > room + 0.5)
        {
            text.ToolTip = value;
            text.SetValue(CutToolTipProperty, true);
        }
        else if (ours)
        {
            text.ClearValue(FrameworkElement.ToolTipProperty);
            text.ClearValue(CutToolTipProperty);
        }
    }

    private static bool InCell(DependencyObject element)
    {
        for (var node = element; node != null; node = VisualTreeHelper.GetParent(node))
            if (node is DataGridCell) return true;
        return false;
    }

    // An implicit style of the screen or the app. TryFindResource would also hand back the theme's own style,
    // whose template would look like the screen had chosen one.
    private static Style? ImplicitStyle(FrameworkElement element, Type target)
    {
        for (DependencyObject? node = element; node != null;
             node = LogicalTreeHelper.GetParent(node) ?? (node as Visual is { } visual ? VisualTreeHelper.GetParent(visual) : null))
        {
            if (node is FrameworkElement owner && owner.Resources.Contains(target)) return owner.Resources[target] as Style;
        }
        return Application.Current?.Resources[target] as Style;
    }

    private static bool Sets(Style? style, DependencyProperty property) => Value(style, property) != null;

    // The value a style, or a style it is based on, sets for a property.
    private static object? Value(Style? style, DependencyProperty property)
    {
        for (; style != null; style = style.BasedOn)
        {
            var setter = style.Setters.OfType<Setter>().LastOrDefault(s => s.Property == property);
            if (setter != null) return setter.Value;
        }
        return null;
    }
}
