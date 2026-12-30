using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>What one column holds, measured on one line.</summary>
internal sealed class ColumnContent
{
    public double Header { get; set; }
    /// <summary>Header with only its longest word on a line.</summary>
    public double HeaderWord { get; set; }
    public double Cells { get; set; }
    /// <summary>Cells with only the longest word of their wrapping text on a line.</summary>
    public double Word { get; set; }
    /// <summary>Widest part that must never wrap or be cut: amounts, dates, numbers, badges, buttons.</summary>
    public double Rigid { get; set; }
    public bool HasCells { get; set; }
    public bool HasText { get; set; }
    public bool HasControls { get; set; }
    /// <summary>A text box or picker in a cell: its empty width says nothing about the room it needs.</summary>
    public bool HasInputs { get; set; }
    /// <summary>Where the cells put their content; null until a cell has been seen.</summary>
    public HorizontalAlignment? Alignment { get; set; }
}

/// <summary>Reads the natural widths of a laid-out grid without leaving any element measured without a limit.</summary>
public static class DataGridColumnMeasurer
{
    // Amounts, quantities, dates, times, phone and bill numbers: digits with the few words that go with them.
    private static readonly Regex Figure = new(
        @"^(?=[^0-9]*[0-9])(?:[\s0-9.,:/+\-()%₹#×–—]|Rs\.?|AM|PM|CR|DR|days?|kgs?|gms?|g|ml|ltr|pcs?|nos?|x|d)+$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex LineEnds = new(@"\s+|(?<=[-/])", RegexOptions.Compiled);

    private static readonly Size Unlimited = new(double.PositiveInfinity, double.PositiveInfinity);

    public static bool IsFigure(string? text) => !string.IsNullOrWhiteSpace(text) && Figure.IsMatch(text.Trim());

    internal static Dictionary<DataGridColumn, ColumnContent> Measure(DataGrid grid, IReadOnlyList<DataGridColumn> columns)
    {
        var result = columns.ToDictionary(c => c, _ => new ColumnContent());
        MeasureHeaders(grid, result);

        var samples = new Dictionary<DataGridColumn, (TextBlock Text, double Chrome)>();
        foreach (var row in Find<DataGridRow>(grid)
                     .Where(r => ItemsControl.ItemsControlFromItemContainer(r) == grid)
                     .Take(DataGridFitConstants.MeasuredRowLimit))
        {
            foreach (var cell in Find<DataGridCell>(row))
            {
                if (result.TryGetValue(cell.Column, out var content)) MeasureCell(cell, content, samples);
            }
        }

        foreach (var (column, sample) in samples)
        {
            if (column is DataGridTextColumn { Binding: Binding binding })
                MeasureData(grid, binding, sample, result[column]);
        }
        return result;
    }

    private static void MeasureHeaders(DataGrid grid, Dictionary<DataGridColumn, ColumnContent> result)
    {
        foreach (var header in Find<DataGridColumnHeader>(grid))
        {
            if (header.Column is not { } column || !result.TryGetValue(column, out var content)) continue;
            header.Measure(Unlimited);
            content.Header = header.DesiredSize.Width;
            content.HeaderWord = content.Header;
            header.Measure(new Size(column.ActualWidth, double.PositiveInfinity));

            if (column.Header is not string text) continue;
            var chrome = content.Header - TextWidth(header, text);
            content.HeaderWord = Math.Min(content.Header, LongestWordWidth(header, text) + Math.Max(0, chrome));
        }
    }

    private static void MeasureCell(DataGridCell cell, ColumnContent content,
        Dictionary<DataGridColumn, (TextBlock, double)> samples)
    {
        cell.Measure(Unlimited);
        var natural = cell.DesiredSize.Width;
        var texts = new List<TextBlock>();
        var controls = false;
        var inputs = false;
        Collect(cell, texts, ref controls, ref inputs);
        var widest = texts.Count == 0 ? 0 : texts.Max(t => t.DesiredSize.Width);
        var chrome = Math.Max(0, natural - widest);
        var rigid = controls || texts.Count == 0
            ? natural
            : texts.Where(t => !MayWrap(t)).Select(t => chrome + t.DesiredSize.Width).DefaultIfEmpty(chrome).Max();

        content.HasCells = true;
        content.HasText |= texts.Count > 0;
        content.HasControls |= controls;
        content.HasInputs |= inputs;
        content.Cells = Math.Max(content.Cells, natural);
        content.Rigid = Math.Max(content.Rigid, rigid);
        content.Alignment ??= AlignmentOf(cell);
        foreach (var text in texts.Where(MayWrap))
            content.Word = Math.Max(content.Word, chrome + SideMargin(text) + LongestWordWidth(text, TextOf(text)));
        if (texts.Count == 1 && cell.Column is DataGridTextColumn)
            samples.TryAdd(cell.Column, (texts[0], chrome + SideMargin(texts[0])));

        cell.Measure(new Size(cell.Column.ActualWidth, double.PositiveInfinity));
    }

    // A desired width includes the margin; a measured string does not.
    private static double SideMargin(FrameworkElement element) => element.Margin.Left + element.Margin.Right;

    // Text that wraps, or is trimmed on purpose, may be narrowed. Figures and right-aligned values never are.
    private static bool MayWrap(TextBlock text) =>
        (text.TextWrapping != TextWrapping.NoWrap || text.TextTrimming != TextTrimming.None)
        && text.HorizontalAlignment != HorizontalAlignment.Right && text.TextAlignment != TextAlignment.Right
        && !IsFigure(TextOf(text));

    // Visible texts of a cell; a button or input counts as one solid block.
    private static void Collect(DependencyObject parent, List<TextBlock> texts, ref bool controls, ref bool inputs)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is TextBoxBase or ComboBox or DatePicker) controls = inputs = true;
            else if (child is ButtonBase) controls = true;
            else if (child is TextBlock text)
            {
                if (TextOf(text).Length > 0) texts.Add(text);
            }
            else Collect(child, texts, ref controls, ref inputs);
        }
    }

    private static HorizontalAlignment? AlignmentOf(DataGridCell cell)
    {
        var presenter = Find<ContentPresenter>(cell).FirstOrDefault();
        var content = cell.Content as FrameworkElement
                      ?? (presenter != null && VisualTreeHelper.GetChildrenCount(presenter) > 0
                          ? VisualTreeHelper.GetChild(presenter, 0) as FrameworkElement : null);
        if (content == null) return null;
        if (content.HorizontalAlignment is HorizontalAlignment.Right or HorizontalAlignment.Center)
            return content.HorizontalAlignment;
        return content is TextBlock { TextAlignment: TextAlignment.Right } ? HorizontalAlignment.Right
            : content is TextBlock { TextAlignment: TextAlignment.Center } ? HorizontalAlignment.Center
            : HorizontalAlignment.Left;
    }

    // Rows scrolled into view later must fit too: take the longest value of the bound property over the data.
    private static void MeasureData(DataGrid grid, Binding binding, (TextBlock Text, double Chrome) sample,
        ColumnContent content)
    {
        if (binding.Path?.Path is not { Length: > 0 } path) return;
        var culture = binding.ConverterCulture ?? grid.Language.GetSpecificCulture();
        string longestText = string.Empty, longestFigure = string.Empty, longestWord = string.Empty;
        foreach (var item in grid.Items.Cast<object>().Take(DataGridFitConstants.MeasuredItemLimit))
        {
            var value = Format(binding, path, item, culture);
            if (IsFigure(value))
            {
                if (value.Length > longestFigure.Length) longestFigure = value;
            }
            else
            {
                if (value.Length > longestText.Length) longestText = value;
                foreach (var word in Words(value))
                    if (word.Length > longestWord.Length) longestWord = word;
            }
        }

        double Width(string value) => value.Length == 0
            ? 0 : TextWidth(sample.Text, value) + sample.Chrome + DataGridFitConstants.DataTextSlack;

        var figure = Width(longestFigure);
        content.Cells = Math.Max(content.Cells, Math.Max(figure, Width(longestText)));
        if (longestWord.Length > 0 && MayWrap(sample.Text))
            content.Word = Math.Max(content.Word, Width(longestWord));
        content.Rigid = Math.Max(content.Rigid, MayWrap(sample.Text) || IsFigure(TextOf(sample.Text)) ? figure : content.Cells);
    }

    private static string Format(Binding binding, string path, object item, CultureInfo culture)
    {
        try
        {
            object? value = item;
            foreach (var name in path.Split('.'))
                value = value == null ? null : TypeDescriptor.GetProperties(value).Find(name, false)?.GetValue(value);
            if (binding.Converter != null)
                value = binding.Converter.Convert(value, typeof(string), binding.ConverterParameter, culture);
            if (value == null) return string.Empty;
            if (binding.StringFormat is not { } format) return Convert.ToString(value, culture) ?? string.Empty;
            return string.Format(culture, format.Contains("{0") ? format : "{0:" + format + "}", value);
        }
        catch (Exception) { return string.Empty; }   // an unreadable value only loses its say in the width
    }

    // The pieces a line can end on: WPF wraps at spaces and after hyphens and slashes.
    private static string[] Words(string value) => LineEnds.Split(value).Where(w => w.Length > 0).ToArray();

    private static double LongestWordWidth(FrameworkElement owner, string value) =>
        Words(value).Select(w => TextWidth(owner, w)).DefaultIfEmpty(0).Max();

    public static string TextOf(TextBlock text) =>
        text.Text.Length > 0 ? text.Text : new TextRange(text.ContentStart, text.ContentEnd).Text;

    /// <summary>Width of <paramref name="value"/> on one line in the font of a header or cell text.</summary>
    public static double TextWidth(FrameworkElement owner, string value)
    {
        var typeface = new Typeface(TextElement.GetFontFamily(owner), TextElement.GetFontStyle(owner),
            TextElement.GetFontWeight(owner), TextElement.GetFontStretch(owner));
        return new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
                TextElement.GetFontSize(owner), Brushes.Black, VisualTreeHelper.GetDpi(owner).PixelsPerDip)
            .WidthIncludingTrailingWhitespace;
    }

    // Visual descendants of a type; the search stops at a match, so nested grids are not walked into.
    public static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            else if (child is not DataGridRow || typeof(T) == typeof(DataGridRow))
                foreach (var nested in Find<T>(child)) yield return nested;
        }
    }
}
