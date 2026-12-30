using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using POS.Client.Constants;

namespace POS.Client.Helpers;

/// <summary>
/// The fit of one grid: remembers how each column was designed, and re-fits (once, after layout) when the grid's
/// width or visibility changes, a column appears, or - grids that follow their content only - rows arrive. Editable
/// and billing grids are only shrunk when their designed widths overflow, so nothing moves while a cashier types.
/// </summary>
internal sealed class DataGridFitSession
{
    private static readonly DependencyPropertyDescriptor ColumnVisibility =
        DependencyPropertyDescriptor.FromProperty(DataGridColumn.VisibilityProperty, typeof(DataGridColumn));

    private readonly DataGrid _grid;
    private readonly Dictionary<DataGridColumn, ColumnRecord> _columns = new();
    private readonly List<DataGridColumn> _watched = new();
    private bool _pending;
    private string _signature = string.Empty;
    private int _fits;

    public DataGridFitSession(DataGrid grid)
    {
        _grid = grid;
        grid.IsVisibleChanged += (_, _) => Changed();
        grid.Loaded += (_, _) => { Watch(); Changed(); };
        grid.Unloaded += (_, _) => Unwatch();
        grid.Columns.CollectionChanged += (_, _) => { Watch(); Changed(); };
        ((INotifyCollectionChanged)grid.Items).CollectionChanged += (_, _) =>
        {
            if (DataGridFitter.FollowsContent(grid)) Changed();
        };
        if (grid.IsLoaded) Watch();
    }

    /// <summary>The scroll viewer of the grid's rows, found at the first fit.</summary>
    public ScrollViewer? Viewer { get; private set; }

    /// <summary>Something outside the fit changed the grid: fit again after layout.</summary>
    public void Changed()
    {
        _fits = 0;
        Schedule();
    }

    public void Schedule()
    {
        if (_pending || _fits >= DataGridFitConstants.MaxFitsPerChange) return;
        _pending = true;
        _grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Run));
    }

    // DependencyPropertyDescriptor holds its targets strongly, so the watch ends when the grid unloads.
    private void Watch()
    {
        Unwatch();
        foreach (var column in _grid.Columns)
        {
            ColumnVisibility.AddValueChanged(column, OnColumnVisibility);
            _watched.Add(column);
        }
    }

    private void Unwatch()
    {
        foreach (var column in _watched) ColumnVisibility.RemoveValueChanged(column, OnColumnVisibility);
        _watched.Clear();
    }

    private void OnColumnVisibility(object? sender, EventArgs e) => Changed();

    private void Run()
    {
        _pending = false;
        _fits++;
        // A fit that fails must never block billing: the grid just stays as it was.
        try { Fit(); }
        catch (Exception ex) { Trace.TraceWarning($"Column fit skipped: {ex.Message}"); }
    }

    private void Fit()
    {
        if (!_grid.IsVisible || _grid.ActualWidth <= 0 || _grid.Columns.Count == 0) return;
        if (Window.GetWindow(_grid) is { } window && WindowScaler.IsExcluded(window.GetType())) return;

        var columns = _grid.Columns.Where(c => c.Visibility == Visibility.Visible).ToList();
        foreach (var column in columns) Remember(column);
        Prepare(columns);
        _grid.UpdateLayout();

        Viewer ??= DataGridColumnMeasurer.Find<ScrollViewer>(_grid).FirstOrDefault();
        if (Viewer == null) return;
        var available = Viewer.ViewportWidth
                        - (_grid.HeadersVisibility.HasFlag(DataGridHeadersVisibility.Row) ? _grid.RowHeaderActualWidth : 0);
        if (available <= 0) return;

        var contents = DataGridColumnMeasurer.Measure(_grid, columns);
        AlignHeaders(columns, contents);

        if (DataGridFitter.FollowsContent(_grid)) FitToContent(columns, contents, available);
        else FitDesign(columns, contents, available);
    }

    private ColumnRecord Remember(DataGridColumn column)
    {
        if (!_columns.TryGetValue(column, out var record))
        {
            _columns[column] = record = new ColumnRecord
            {
                Width = column.Width, MinWidth = column.MinWidth, HeaderStyle = DataGridLook.OwnHeaderStyle(column),
            };
        }
        else if (!SameSetting(record.Applied ?? record.Width, column.Width))
        {
            // The user dragged it (or the screen set it): that is the width to keep from now on.
            record.Width = column.Width;
            record.MinWidth = Math.Min(record.MinWidth, column.MinWidth);
            record.Applied = null;
            record.Pinned = true;
        }
        return record;
    }

    private void Prepare(List<DataGridColumn> columns)
    {
        var follows = DataGridFitter.FollowsContent(_grid);
        if (follows)
        {
            DataGridLook.PrepareRows(_grid);
            DataGridLook.PrepareCells(_grid, columns);
        }
        foreach (var column in columns)
        {
            var record = _columns[column];
            if (record.TextPrepared || column is not DataGridTextColumn text) continue;
            record.TextPrepared = true;
            DataGridLook.PrepareText(text, follows);
        }
    }

    private void AlignHeaders(List<DataGridColumn> columns, Dictionary<DataGridColumn, ColumnContent> contents)
    {
        foreach (var column in columns)
        {
            var record = _columns[column];
            // Billing grids keep their header alignment.
            HorizontalAlignment? alignment = !DataGridFitter.FollowsContent(_grid) ? null
                : column is DataGridTextColumn text ? DataGridLook.AlignmentOf(text) : contents[column].Alignment;
            if (record.HeaderPrepared && (record.Alignment != null || alignment == null)) continue;
            record.HeaderPrepared = true;
            record.Alignment = alignment;
            DataGridLook.PrepareHeader(_grid, column, record.HeaderStyle, alignment);
        }
    }

    // Content decides the widths: each column gets what it shows, and spare space is shared by that.
    private void FitToContent(List<DataGridColumn> columns, Dictionary<DataGridColumn, ColumnContent> contents,
        double available)
    {
        var rooms = columns.Select(c => ContentRoom(c, _columns[c], contents[c])).ToList();
        var signature = Signature(columns, rooms, available);
        if (signature == _signature && columns.All(IsAsApplied)) return;
        _signature = signature;

        var widths = ColumnFitMath.Fit(rooms, available);
        for (var i = 0; i < columns.Count; i++)
        {
            var record = _columns[columns[i]];
            if (!record.Pinned) Apply(columns[i], record, new DataGridLength(widths[i]), Math.Min(record.MinWidth, widths[i]));
        }
    }

    private static ColumnRoom ContentRoom(DataGridColumn column, ColumnRecord record, ColumnContent content)
    {
        // Kept as designed: a dragged column, and inputs or drawings (bars, pictures) with no width of their own.
        if (record.Pinned || (content.HasInputs && record.Width.IsAbsolute)
            || (content.HasCells && !content.HasText && !content.HasControls))
            return Solid(record.Width.IsAbsolute ? record.Width.Value : column.ActualWidth);

        var asked = record.MinWidth > DataGridFitConstants.DefaultColumnMinWidth ? record.MinWidth : 0;
        var preferred = Math.Max(Math.Max(content.Header, content.Cells), asked);
        // An empty grid keeps its designed look.
        if (!content.HasCells && record.Width.IsAbsolute) preferred = Math.Max(preferred, record.Width.Value);

        var comfort = Math.Max(Math.Max(content.Cells, content.HeaderWord), asked);
        var floor = comfort;
        var word = comfort;
        if (content.Cells > content.Rigid)
        {
            floor = Math.Max(Math.Max(content.Rigid, content.HeaderWord),
                Math.Min(content.Cells, Math.Max(DataGridFitConstants.TextFloorWidth, asked)));
            word = Math.Max(floor, Math.Min(content.Word, DataGridFitConstants.WordWidthCap));
        }

        var max = column.MaxWidth;
        var weight = content.HasControls ? 0 : Math.Min(preferred, max);
        return new ColumnRoom(Math.Min(preferred, max), Math.Min(comfort, max), Math.Min(word, max),
            Math.Min(floor, max), weight);
    }

    // Billing screens: the design stands unless it overflows; then only left-aligned text gives way, and never below a
    // MinWidth the screen asked for (the item name keeps its room).
    private void FitDesign(List<DataGridColumn> columns, Dictionary<DataGridColumn, ColumnContent> contents,
        double available)
    {
        var rooms = columns.Select(c => DesignRoom(c, _columns[c], contents[c])).ToList();
        var signature = Signature(columns, rooms, available);
        if (signature == _signature && columns.All(IsAsApplied)) return;
        _signature = signature;

        if (rooms.Sum(r => r.Preferred) <= available)
        {
            foreach (var column in columns)
            {
                var record = _columns[column];
                if (record.Applied == null) continue;
                Apply(column, record, record.Width, record.MinWidth);
                record.Applied = null;
            }
            return;
        }

        var widths = ColumnFitMath.Fit(rooms, available);
        for (var i = 0; i < columns.Count; i++)
        {
            var record = _columns[columns[i]];
            if (record.Pinned || record.Width.IsAuto) continue;
            // A star column stays a star, so it still takes up the scroll bar that typed rows bring.
            var width = record.Width.IsStar ? record.Width : new DataGridLength(widths[i]);
            Apply(columns[i], record, width, record.Width.IsStar ? widths[i] : Math.Min(record.MinWidth, widths[i]));
        }
    }

    private static ColumnRoom DesignRoom(DataGridColumn column, ColumnRecord record, ColumnContent content)
    {
        var design = record.Width.IsAbsolute ? record.Width.Value
            : record.Width.IsStar ? Math.Max(record.MinWidth, DataGridFitConstants.TextFloorWidth) : column.ActualWidth;
        var mayShrink = !record.Pinned && !record.Width.IsAuto
                        && (record.Width.IsStar || (column is DataGridTextColumn text
                                                    && DataGridLook.AlignmentOf(text) == HorizontalAlignment.Left));
        if (!mayShrink) return Solid(design);

        var comfort = Math.Min(design, Math.Max(Math.Max(content.Cells, content.HeaderWord), content.Rigid));
        var asked = record.MinWidth > DataGridFitConstants.DefaultColumnMinWidth ? record.MinWidth : 0;
        var least = Math.Max(Math.Max(DataGridFitConstants.TextFloorWidth, content.HeaderWord),
            Math.Max(content.Rigid, asked));
        var floor = Math.Min(comfort, least);
        comfort = Math.Max(comfort, Math.Min(design, asked));
        floor = Math.Max(floor, Math.Min(design, asked));
        return new ColumnRoom(design, comfort, floor, floor, 0);
    }

    private static ColumnRoom Solid(double width) => new(width, width, width, width, 0);

    private string Signature(List<DataGridColumn> columns, List<ColumnRoom> rooms, double available) =>
        $"{available:0}|" + string.Join(";", columns.Zip(rooms,
            (c, r) => $"{_grid.Columns.IndexOf(c)}:{r.Preferred:0},{r.Comfort:0},{r.Word:0},{r.Floor:0},{r.Weight:0}"));

    private bool IsAsApplied(DataGridColumn column) =>
        _columns[column].Applied is not { } applied || SameSetting(applied, column.Width);

    private static void Apply(DataGridColumn column, ColumnRecord record, DataGridLength width, double minWidth)
    {
        if (Math.Abs(column.MinWidth - minWidth) > 0.5) column.MinWidth = minWidth;
        // WPF may draw a column narrower than it was set, so the drawn width counts too.
        if (!SameSetting(column.Width, width)
            || (width.IsAbsolute && Math.Abs(column.Width.DisplayValue - width.Value) > 0.5))
            column.Width = width;
        record.Applied = width;
    }

    private static bool SameSetting(DataGridLength a, DataGridLength b) =>
        a.UnitType == b.UnitType && (a.IsAuto || Math.Abs(a.Value - b.Value) < 0.5);

    private sealed class ColumnRecord
    {
        public DataGridLength Width { get; set; }
        public double MinWidth { get; set; }
        /// <summary>The header style the screen gave this column itself.</summary>
        public Style? HeaderStyle { get; set; }
        /// <summary>What the fit last set; null while the column is as designed.</summary>
        public DataGridLength? Applied { get; set; }
        public bool Pinned { get; set; }
        public bool TextPrepared { get; set; }
        public bool HeaderPrepared { get; set; }
        public HorizontalAlignment? Alignment { get; set; }
    }
}
