using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using POS.Client.Constants;
using POS.Client.Helpers;

namespace POS.Client.Services.Export;

/// <summary>
/// Draws an <see cref="ExportDocument"/> as an A4 table document (a FlowDocument table cannot repeat
/// its header row on every page). The letterhead block (company logo at its left) is on page 1, the column header repeats on
/// every page, the totals row comes last and the footer reads "Page x of y · generated ...".
/// A4 landscape is used unless the first table has at most <see cref="MaxPortraitColumns"/> columns.
/// </summary>
public sealed class PdfTablePaginator : DocumentPaginator
{
    public const int MaxPortraitColumns = 6;

    private const double A4ShortSide = 793.7, A4LongSide = 1122.5;   // 210 x 297 mm @ 96 dpi
    private const double Margin = 36, FooterHeight = 26, RowHeight = 18, CellPadding = 4;
    private const double BodyFontSize = 9, HeaderFontSize = 9, BusinessFontSize = 15, TitleFontSize = 12, SmallFontSize = 8;
    private const double MinColumnWeight = 6, MaxColumnWeight = 40, BlockGap = 4;
    private const double LogoGap = 10;
    private const int WeightSampleRows = 200;
    private const string FontName = "Segoe UI";

    private static readonly Brush Ink = Brushes.Black;
    private static readonly Brush Muted = Solid(0x55, 0x5B, 0x66);
    private static readonly Brush HeaderFill = Solid(0xE8, 0xEC, 0xF1);
    private static readonly Brush SectionFill = Solid(0xF1, 0xF3, 0xF6);
    private static readonly Pen RuleHeavy = FrozenPen(Solid(0x33, 0x3A, 0x45), 0.8);
    private static readonly Pen RuleLight = FrozenPen(Solid(0xD8, 0xDC, 0xE2), 0.5);

    private static Brush Solid(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    private enum LineKind { Section, SectionItem, Header, Row, Totals, Message }

    private sealed record Table(IReadOnlyList<ExportColumn> Columns, double[] Widths);
    private sealed record Line(LineKind Kind, Table? Table = null, string[]? Cells = null, string? Left = null, string? Right = null);

    private readonly ExportDocument _doc;
    private readonly ExportHeader _header;
    private readonly bool _landscape;
    private readonly List<List<Line>> _pages = new();
    private readonly double _contentWidth;
    private readonly string _generated;
    private readonly string _businessName;
    private readonly double _blockHeight;
    private readonly ImageSource _logo;
    private readonly Size _logoSize;
    private readonly double _letterheadLeft, _letterheadWidth;
    private readonly Typeface _regular = new(FontName);
    private readonly Typeface _bold = new(new FontFamily(FontName), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public PdfTablePaginator(ExportDocument doc, ExportHeader header, ImageSource? logo = null)
    {
        _doc = doc;
        _header = header;
        var firstTable = doc.Sheets.FirstOrDefault(s => s.Columns.Count > 0);
        _landscape = firstTable == null || firstTable.Columns.Count > MaxPortraitColumns;
        PageSize = _landscape ? new Size(A4LongSide, A4ShortSide) : new Size(A4ShortSide, A4LongSide);
        _contentWidth = PageSize.Width - 2 * Margin;
        _generated = ExportFormatting.FormatGenerated(header.GeneratedAt, header.GeneratedBy, ExportLimits.IstSuffix);
        _businessName = string.IsNullOrWhiteSpace(header.BusinessName) ? string.Empty : header.BusinessName;
        _logo = logo ?? PrintBranding.Logo;
        _logoSize = FitLogo(_logo);
        _letterheadLeft = Margin + _logoSize.Width + LogoGap;
        _letterheadWidth = _contentWidth - _logoSize.Width - LogoGap;
        _blockHeight = Math.Max(MeasureLetterhead(), LogoBlockHeight);
        BuildPages();
    }

    public static bool IsLandscapeFor(int columnCount) => columnCount > MaxPortraitColumns;

    public override bool IsPageCountValid => true;
    public override int PageCount => _pages.Count;
    public override Size PageSize { get; set; }
    public override IDocumentPaginatorSource? Source => null;

    // ── Layout ──────────────────────────────────────────────────────────────

    private void BuildPages()
    {
        var capacity = PageSize.Height - 2 * Margin - FooterHeight;
        var current = new List<Line>();
        var used = _blockHeight;

        void Add(Line line, Line? repeatHeader)
        {
            if (used + RowHeight > capacity)
            {
                _pages.Add(current);
                current = new List<Line>();
                used = 0;
                if (repeatHeader != null) { current.Add(repeatHeader); used += RowHeight; }
            }
            current.Add(line);
            used += RowHeight;
        }

        foreach (var sheet in _doc.Sheets)
        {
            if (sheet.Sections != null)
                foreach (var section in sheet.Sections)
                {
                    Add(new Line(LineKind.Section, Left: section.Title), null);
                    foreach (var (label, value) in section.Items)
                        Add(new Line(LineKind.SectionItem, Left: label, Right: value), null);
                }

            if (sheet.Columns.Count == 0) continue;

            var table = new Table(sheet.Columns, ComputeWidths(sheet.Columns, sheet.Rows));
            var header = new Line(LineKind.Header, table, sheet.Columns.Select(c => c.Header).ToArray());
            Add(header, null);

            if (sheet.Rows.Count == 0)
            {
                Add(new Line(LineKind.Message, Left: XlsxTableWriter.NoRecordsText), header);
                continue;
            }

            foreach (var row in sheet.Rows)
                Add(new Line(LineKind.Row, table, sheet.Columns.Select(c => ExportFormatting.FormatCell(c.Kind, c.Value(row))).ToArray()), header);

            if (ExportTotals.HasAny(sheet.Columns))
                Add(new Line(LineKind.Totals, table, TotalsCells(sheet.Columns, sheet.Rows)), header);
        }

        _pages.Add(current);
    }

    private static string[] TotalsCells(IReadOnlyList<ExportColumn> cols, IReadOnlyList<object> rows)
    {
        var totals = ExportTotals.Compute(cols, rows);
        var cells = new string[cols.Count];
        for (var i = 0; i < cols.Count; i++)
            cells[i] = totals[i] == null
                ? string.Empty
                : ExportFormatting.FormatCell(cols[i].Total == ExportTotal.Count ? ExportCellKind.Integer : cols[i].Kind, totals[i]);
        if (cols[0].Total == ExportTotal.None) cells[0] = ExportTotals.TotalLabel;
        return cells;
    }

    private double[] ComputeWidths(IReadOnlyList<ExportColumn> cols, IReadOnlyList<object> rows)
    {
        var weights = new double[cols.Count];
        for (var i = 0; i < cols.Count; i++)
        {
            double widest = cols[i].Header.Length;
            if (cols[i].WidthHint > 0) widest = cols[i].WidthHint;
            else
                for (var r = 0; r < Math.Min(rows.Count, WeightSampleRows); r++)
                    widest = Math.Max(widest, ExportFormatting.FormatCell(cols[i].Kind, cols[i].Value(rows[r])).Length);
            weights[i] = Math.Clamp(widest, MinColumnWeight, MaxColumnWeight);
        }
        var scale = _contentWidth / weights.Sum();
        return weights.Select(w => w * scale).ToArray();
    }

    // ── Drawing ─────────────────────────────────────────────────────────────

    /// <summary>Pages are laid out in the constructor, so there is nothing left to compute.</summary>
    public override void ComputePageCount() { }

    public override DocumentPage GetPage(int pageNumber)
    {
        if (pageNumber < 0 || pageNumber >= _pages.Count) return DocumentPage.Missing;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, PageSize.Width, PageSize.Height));
            var y = Margin;
            if (pageNumber == 0) y = DrawLetterhead(dc, y);
            foreach (var line in _pages[pageNumber])
            {
                DrawLine(dc, line, y);
                y += RowHeight;
            }
            DrawFooter(dc, pageNumber);
        }
        var size = PageSize;
        return new DocumentPage(visual, size, new Rect(size), new Rect(size));
    }

    private static Size FitLogo(ImageSource logo)
    {
        var scale = Math.Min(PrintLayout.LogoMaxWidth / logo.Width, PrintLayout.LogoMaxHeight / logo.Height);
        return new Size(logo.Width * scale, logo.Height * scale);
    }

    private double LogoBlockHeight => _logoSize.Height + 2 * BlockGap;

    private double MeasureLetterhead()
    {
        var h = 0d;
        if (_businessName.Length > 0) h += Format(_businessName, _bold, BusinessFontSize, Ink, _letterheadWidth).Height + BlockGap;
        if (!string.IsNullOrWhiteSpace(_header.Gstin)) h += Format($"GSTIN: {_header.Gstin}", _regular, BodyFontSize, Muted, _letterheadWidth).Height;
        h += Format(_doc.Title, _bold, TitleFontSize, Ink, _letterheadWidth).Height + BlockGap;
        if (_doc.Filters.Count > 0) h += Format(ExportFormatting.FormatFilters(_doc.Filters), _regular, BodyFontSize, Muted, _letterheadWidth, maxLines: 4).Height;
        h += Format(_generated, _regular, SmallFontSize, Muted, _letterheadWidth).Height + 2 * BlockGap;
        return h;
    }

    private double DrawLetterhead(DrawingContext dc, double y)
    {
        double Draw(string text, Typeface face, double size, Brush brush, int maxLines = 1, double gap = 0)
        {
            var ft = Format(text, face, size, brush, _letterheadWidth, maxLines: maxLines);
            dc.DrawText(ft, new Point(_letterheadLeft, y));
            return ft.Height + gap;
        }

        var top = y;
        dc.DrawImage(_logo, new Rect(new Point(Margin, top), _logoSize));

        if (_businessName.Length > 0) y += Draw(_businessName, _bold, BusinessFontSize, Ink, gap: BlockGap);
        if (!string.IsNullOrWhiteSpace(_header.Gstin)) y += Draw($"GSTIN: {_header.Gstin}", _regular, BodyFontSize, Muted);
        y += Draw(_doc.Title, _bold, TitleFontSize, Ink, gap: BlockGap);
        if (_doc.Filters.Count > 0) y += Draw(ExportFormatting.FormatFilters(_doc.Filters), _regular, BodyFontSize, Muted, maxLines: 4);
        y += Draw(_generated, _regular, SmallFontSize, Muted, gap: 2 * BlockGap);
        return Math.Max(y, top + LogoBlockHeight);
    }

    private void DrawLine(DrawingContext dc, Line line, double y)
    {
        var rect = new Rect(Margin, y, _contentWidth, RowHeight);
        switch (line.Kind)
        {
            case LineKind.Section:
                dc.DrawRectangle(SectionFill, null, rect);
                DrawText(dc, line.Left ?? string.Empty, _bold, HeaderFontSize, Margin + CellPadding, y, _contentWidth - 2 * CellPadding, false);
                break;
            case LineKind.SectionItem:
                DrawText(dc, line.Left ?? string.Empty, _regular, BodyFontSize, Margin + CellPadding, y, _contentWidth / 2, false);
                DrawText(dc, line.Right ?? string.Empty, _regular, BodyFontSize, Margin + _contentWidth / 2, y, _contentWidth / 2 - CellPadding, true);
                dc.DrawLine(RuleLight, new Point(Margin, y + RowHeight), new Point(Margin + _contentWidth, y + RowHeight));
                break;
            case LineKind.Message:
                DrawText(dc, line.Left ?? string.Empty, _regular, BodyFontSize, Margin + CellPadding, y, _contentWidth, false);
                break;
            default:
                DrawTableLine(dc, line, rect, y);
                break;
        }
    }

    private void DrawTableLine(DrawingContext dc, Line line, Rect rect, double y)
    {
        var table = line.Table!;
        var face = line.Kind == LineKind.Row ? _regular : _bold;
        if (line.Kind == LineKind.Header) dc.DrawRectangle(HeaderFill, null, rect);

        var x = Margin;
        for (var i = 0; i < table.Columns.Count; i++)
        {
            var right = ExportFormatting.IsNumeric(table.Columns[i].Kind);
            DrawText(dc, line.Cells![i], face, line.Kind == LineKind.Header ? HeaderFontSize : BodyFontSize,
                x + CellPadding, y, table.Widths[i] - 2 * CellPadding, right);
            x += table.Widths[i];
        }

        var rule = line.Kind == LineKind.Row ? RuleLight : RuleHeavy;
        if (line.Kind == LineKind.Totals) dc.DrawLine(rule, new Point(Margin, y), new Point(Margin + _contentWidth, y));
        else dc.DrawLine(rule, new Point(Margin, y + RowHeight), new Point(Margin + _contentWidth, y + RowHeight));
    }

    private void DrawFooter(DrawingContext dc, int pageNumber)
    {
        var text = $"Page {pageNumber + 1} of {PageCount} · {_generated.Replace("Generated", "generated")}";
        var y = PageSize.Height - Margin - FooterHeight + 8;
        dc.DrawText(Format(text, _regular, SmallFontSize, Muted, _contentWidth), new Point(Margin, y));
    }

    private void DrawText(DrawingContext dc, string text, Typeface face, double size, double x, double y, double width, bool right)
    {
        if (text.Length == 0 || width <= 0) return;
        var ft = Format(text, face, size, Ink, width, right);
        dc.DrawText(ft, new Point(x, y + (RowHeight - ft.Height) / 2));
    }

    private static FormattedText Format(string text, Typeface face, double size, Brush brush, double width,
        bool right = false, int maxLines = 1) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, 1.0)
        {
            MaxTextWidth = width,
            MaxLineCount = maxLines,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = right ? TextAlignment.Right : TextAlignment.Left,
        };
}
