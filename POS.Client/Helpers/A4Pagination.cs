using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>One planned A4 sheet: which item rows it carries and whether it also carries the totals / footer.</summary>
public sealed record A4Page(int FirstRow, int RowCount, bool IsLast);

/// <summary>
/// Pure page-break rule for A4 bills (no WPF types, unit-tested): rows never split, every page repeats the
/// head (header + bill info), only the last page carries the footer / totals, and the last
/// page always keeps at least one item row so totals never sit alone on a sheet.
/// <c>repeatHeights[i]</c> is the table heading to redraw when row i starts a page (0 = none).
/// </summary>
public static class A4PagePlanner
{
    public static IReadOnlyList<A4Page> Plan(double pageHeight, double headHeight, double footHeight,
                                             double bottomMargin, IReadOnlyList<double> rowHeights,
                                             IReadOnlyList<double>? repeatHeights = null)
    {
        var pages = new List<A4Page>();
        int n = rowHeights.Count, i = 0;
        while (true)
        {
            double remaining = 0;
            for (int k = i; k < n; k++) remaining += rowHeights[k];
            double repeat = i < n && repeatHeights != null ? repeatHeights[i] : 0;
            if (i >= n || headHeight + repeat + remaining + footHeight <= pageHeight)
            {
                pages.Add(new A4Page(i, n - i, true));
                return pages;
            }

            double avail = pageHeight - headHeight - repeat - bottomMargin, used = 0;
            int take = 0;
            while (i + take < n && used + rowHeights[i + take] <= avail) used += rowHeights[i + take++];
            if (take == 0) take = 1;                        // a single oversized row still advances
            if (i + take == n && n - i > 1) take--;         // keep a row for the totals page
            pages.Add(new A4Page(i, take, false));
            i += take;
        }
    }
}

/// <summary>
/// Paginates an A4 bill document (<see cref="PrintLayout"/> 794 x 1123 DIP) whose item table is an
/// <c>ItemsControl</c> named <see cref="ItemsName"/>. The document is laid out at its natural height
/// (no fixed page height), then cut at row boundaries: head repeated per page, footer on the last page.
/// A bill with more tables (sale return: original invoice, returned, exchange) also names them
/// <see cref="LeadItemsName"/> / <see cref="TailItemsName"/>: they flow one after another, each printed once, and
/// a page that starts inside a table redraws that table's <c>{name}Header</c>. <see cref="FlowStartName"/> marks
/// where the once-only content begins (the repeated head ends there).
/// Every page is scaled to fit the printer's imageable area, so nothing is clipped at the right / bottom.
/// A bill that fits one sheet still renders as a single page.
/// </summary>
public sealed class A4BillPaginator : DocumentPaginator
{
    public const string ItemsName = "A4Items";
    public const string LeadItemsName = "A4LeadItems";
    public const string TailItemsName = "A4TailItems";
    public const string FlowStartName = "A4FlowStart";
    private const string HeaderSuffix = "Header";
    public const string PageInfoName = "PageInfoText";
    private const double BottomMargin = 30;
    private const double LabelFontSize = 10;

    private readonly FrameworkElement _root;
    private readonly Rect _printable;
    private readonly double _rootWidth, _rootHeight;
    private readonly double _headHeight, _rowsStart, _rowsEnd, _bodyLeft, _bodyRight;
    private readonly List<(double Top, double Bottom)> _rows = new();
    // Per row: the table heading redrawn when that row starts a page (empty = none).
    private readonly List<(double Top, double Bottom)> _repeat = new();
    private readonly IReadOnlyList<A4Page> _plan;

    private A4BillPaginator(FrameworkElement root, Rect printable)
    {
        _root = root;
        _printable = printable;
        PageSize = new Size(PrintLayout.A4WidthDip, PrintLayout.A4HeightDip);

        EnsureLaidOut(root);
        _rootWidth = root.ActualWidth;
        _rootHeight = root.ActualHeight;

        var flowStart = Find<FrameworkElement>(root, FlowStartName);
        foreach (var name in new[] { LeadItemsName, ItemsName, TailItemsName })
        {
            var items = Find<ItemsControl>(root, name);
            if (items == null) continue;
            var body = (items.Parent as FrameworkElement) ?? items;
            if (name == ItemsName) (_bodyLeft, _bodyRight) = (X(root, body, 0), X(root, body, body.ActualWidth));

            var header = Find<FrameworkElement>(root, name + HeaderSuffix);
            var repeat = header is { ActualHeight: > 0 } ? (Y(root, header, 0), Y(root, header, header.ActualHeight)) : (0d, 0d);
            bool firstOfTable = true;
            for (int k = 0; k < items.Items.Count; k++)
            {
                if (items.ItemContainerGenerator.ContainerFromIndex(k) is not FrameworkElement c || c.ActualHeight <= 0) continue;
                double top = Y(root, c, 0), bottom = Y(root, c, c.ActualHeight);
                // A table's first row carries whatever sits above it (title, previous table's total), so no
                // heading is left alone at the foot of a page and nothing between two tables is lost.
                if (firstOfTable && _rows.Count > 0) top = _rows[^1].Bottom;
                else if (firstOfTable && flowStart != null) top = Y(root, flowStart, flowStart.ActualHeight);
                _rows.Add((top, bottom));
                _repeat.Add(firstOfTable ? (0d, 0d) : repeat);
                firstOfTable = false;
            }
        }

        if (_rows.Count == 0 || _rootHeight <= PageSize.Height + 0.5)
        {
            _plan = new[] { new A4Page(0, _rows.Count, true) };
            Whole = true;
            return;
        }

        _rowsStart = _rows[0].Top;
        _rowsEnd = _rows[^1].Bottom;
        _headHeight = _rowsStart;
        double footHeight = _rootHeight - _rowsEnd + 1;
        _plan = A4PagePlanner.Plan(PageSize.Height, _headHeight, footHeight, BottomMargin,
                                   _rows.Select(r => r.Bottom - r.Top).ToList(),
                                   _repeat.Select(r => r.Bottom - r.Top).ToList());

        // The bill's own static "Page 1 of 1" would contradict the per-sheet "Page k of N" drawn below.
        if (_plan.Count > 1 && Find<TextBlock>(root, PageInfoName) is { } info) info.Visibility = Visibility.Hidden;
    }

    /// <summary>Paginator for <paramref name="root"/>; <paramref name="printable"/> is the printer's imageable rect (DIP) or the full page.</summary>
    public static A4BillPaginator Create(FrameworkElement root, Rect? printable = null)
        => new(root, printable ?? new Rect(0, 0, PrintLayout.A4WidthDip, PrintLayout.A4HeightDip));

    /// <summary>True when the bill had no item table to cut (renders as one whole page).</summary>
    public bool Whole { get; }

    public IReadOnlyList<A4Page> Plan => _plan;
    public override bool IsPageCountValid => true;
    /// <summary>The plan is computed up front; the base implementation would probe GetPage past the end.</summary>
    public override void ComputePageCount() { }
    public override int PageCount => _plan.Count;
    public override Size PageSize { get; set; }
    public override IDocumentPaginatorSource? Source => null;

    /// <summary>Scale applied to a sheet so it lies inside the imageable area (never enlarges).</summary>
    public double Fit => Math.Min(1.0, Math.Min(
        _printable.Width > 0 ? _printable.Width / PageSize.Width : 1.0,
        _printable.Height > 0 ? _printable.Height / PageSize.Height : 1.0));

    /// <summary>Where a sheet's content ends up on the paper (DIP): inside the printable area by construction; used by tests and diagnostics.</summary>
    public Rect ContentRect(int pageNumber)
    {
        var page = _plan[pageNumber];
        double height;
        if (Whole) height = _rootHeight;
        else
        {
            height = _headHeight + RepeatHeight(page);
            if (page.RowCount > 0) height += _rows[page.FirstRow + page.RowCount - 1].Bottom - _rows[page.FirstRow].Top;
            height += page.IsLast ? _rootHeight - _rowsEnd : 1;
        }
        double fit = Fit;
        return new Rect(_printable.X, _printable.Y, _rootWidth * fit, height * fit);
    }

    private double RepeatHeight(A4Page page)
        => page.RowCount > 0 ? _repeat[page.FirstRow].Bottom - _repeat[page.FirstRow].Top : 0;

    public override DocumentPage GetPage(int pageNumber)
    {
        var page = _plan[pageNumber];
        var dv = new DrawingVisual();
        double fit = Fit;
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(PageSize));
            dc.PushTransform(new MatrixTransform(fit, 0, 0, fit, _printable.X, _printable.Y));

            if (Whole)
            {
                Slice(dc, 0, _rootHeight, 0);
            }
            else
            {
                Slice(dc, 0, _headHeight, 0);
                double rowsTop = _rows[Math.Min(page.FirstRow, _rows.Count - 1)].Top;
                double rowsBottom = page.RowCount > 0 ? _rows[page.FirstRow + page.RowCount - 1].Bottom : rowsTop;
                double destY = _headHeight;
                if (RepeatHeight(page) > 0)
                {
                    Slice(dc, _repeat[page.FirstRow].Top, _repeat[page.FirstRow].Bottom, destY);
                    destY += RepeatHeight(page);
                }
                if (page.RowCount > 0)
                {
                    Slice(dc, rowsTop, rowsBottom, destY);
                    destY += rowsBottom - rowsTop;
                }
                if (page.IsLast)
                {
                    Slice(dc, _rowsEnd - 1, _rootHeight, destY - 1);
                }
                else
                {
                    // Close the table on a continuation sheet.
                    dc.DrawLine(new Pen(Brushes.Black, 1), new Point(_bodyLeft, destY), new Point(_bodyRight, destY));
                }
            }

            if (PageCount > 1)
            {
                var label = new FormattedText($"Page {pageNumber + 1} of {PageCount}", System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, new Typeface("Arial"), LabelFontSize, Brushes.Black, 1.0);
                dc.DrawText(label, new Point(PageSize.Width - 28 - label.Width, PageSize.Height - 20));
            }
            dc.Pop();
        }
        return new DocumentPage(dv, PageSize, new Rect(PageSize), new Rect(PageSize));
    }

    /// <summary>Draws source rows [srcY0, srcY1) of the laid-out document at destY of the sheet.</summary>
    private void Slice(DrawingContext dc, double srcY0, double srcY1, double destY)
    {
        double h = srcY1 - srcY0;
        if (h <= 0) return;
        var brush = new VisualBrush(_root)
        {
            Stretch = Stretch.Fill,
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, srcY0, _rootWidth, h),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, destY, _rootWidth, h),
        };
        dc.DrawRectangle(brush, null, new Rect(0, destY, _rootWidth, h));
    }

    private static double Y(Visual root, FrameworkElement e, double local) => e.TransformToAncestor(root).Transform(new Point(0, local)).Y;
    private static double X(Visual root, FrameworkElement e, double local) => e.TransformToAncestor(root).Transform(new Point(local, 0)).X;

    private static void EnsureLaidOut(FrameworkElement root)
    {
        if (PresentationSource.FromVisual(root) != null && root.ActualHeight > 0)
        {
            root.UpdateLayout();   // hosted in a shown window: it has been laid out against a scrolling (unbounded) height
            return;
        }

        // Not hosted in a shown window (tests, off-screen jobs). Bindings only attach during a layout pass, but that pass
        // squeezes a root whose ancestors were never measured, so: measure, let the pass attach bindings / create the
        // item containers, then measure again at the natural height of the bill.
        var unbounded = new Size(PrintLayout.A4WidthDip, double.PositiveInfinity);
        root.Measure(unbounded);
        root.Arrange(new Rect(root.DesiredSize));
        root.UpdateLayout();
        root.Measure(unbounded);
        root.Arrange(new Rect(root.DesiredSize));
    }

    private static T? Find<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        for (int k = 0, n = VisualTreeHelper.GetChildrenCount(parent); k < n; k++)
        {
            var child = VisualTreeHelper.GetChild(parent, k);
            if (child is T t && t.Name == name) return t;
            var found = Find<T>(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
