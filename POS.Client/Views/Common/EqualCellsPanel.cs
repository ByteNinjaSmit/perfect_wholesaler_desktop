using System.Windows;
using System.Windows.Controls;

namespace POS.Client.Views.Common;

/// <summary>
/// Figures side by side in equal cells with a gap between them. Each cell is at least as wide as the widest child,
/// so nothing touches or is cut; when they do not all fit in one row, they wrap into rows of near-equal length.
/// </summary>
public sealed class EqualCellsPanel : Panel
{
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(EqualCellsPanel),
        new FrameworkPropertyMetadata(16d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty RowGapProperty = DependencyProperty.Register(
        nameof(RowGap), typeof(double), typeof(EqualCellsPanel),
        new FrameworkPropertyMetadata(8d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    public double RowGap
    {
        get => (double)GetValue(RowGapProperty);
        set => SetValue(RowGapProperty, value);
    }

    /// <summary>Cells per row: as many as fit, then evened out so the last row is not left with a single cell.</summary>
    public static int Columns(int count, double cellWidth, double gap, double available)
    {
        if (count <= 1) return 1;
        if (double.IsInfinity(available)) return count;
        var fit = Math.Clamp((int)Math.Floor((available + gap) / (cellWidth + gap)), 1, count);
        var rows = (int)Math.Ceiling(count / (double)fit);
        return (int)Math.Ceiling(count / (double)rows);
    }

    private List<UIElement> Shown => InternalChildren.Cast<UIElement>()
        .Where(child => child.Visibility != Visibility.Collapsed).ToList();

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = Shown;
        if (children.Count == 0) return default;

        foreach (var child in children) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var cell = children.Max(child => child.DesiredSize.Width);
        var columns = Columns(children.Count, cell, Gap, availableSize.Width);
        var rows = children.Chunk(columns).ToList();
        var height = rows.Sum(row => row.Max(child => child.DesiredSize.Height)) + RowGap * (rows.Count - 1);
        var width = cell * columns + Gap * (columns - 1);
        return new Size(Math.Min(width, availableSize.Width), height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = Shown;
        if (children.Count == 0) return finalSize;

        var widest = children.Max(child => child.DesiredSize.Width);
        var columns = Columns(children.Count, widest, Gap, finalSize.Width);
        var width = Math.Max(0, (finalSize.Width - Gap * (columns - 1)) / columns);
        var top = 0d;
        foreach (var row in children.Chunk(columns))
        {
            var height = row.Max(child => child.DesiredSize.Height);
            for (var i = 0; i < row.Length; i++) row[i].Arrange(new Rect(i * (width + Gap), top, width, height));
            top += height + RowGap;
        }
        return finalSize;
    }
}
