using ClosedXML.Excel;
using POS.Client.Constants;

namespace POS.Client.Services.Export;

/// <summary>
/// Writes an <see cref="ExportDocument"/> to .xlsx with ClosedXML (MIT licence, already a project
/// dependency). Cells keep their real type (numbers stay numbers, dates stay dates); the totals row
/// uses SUBTOTAL so it follows the AutoFilter. Card-style sections go on a "Summary" sheet.
/// </summary>
public static class XlsxTableWriter
{
    public const int TableHeaderRow = 7;
    public const string SummarySheetName = "Summary";
    public const string NoRecordsText = "No records";

    private const int BusinessNameRow = 1, GstinRow = 2, TitleRow = 3, FilterRow = 4, GeneratedRow = 5;
    private const double BusinessNameFontSize = 14, TitleFontSize = 12;
    private const double MinColumnWidth = 8, MaxColumnWidth = 50, WidthPadding = 2;
    private const int WidthSampleRows = 200;
    private const int SubtotalSum = 109, SubtotalCount = 103;
    private const string HeaderFillColor = "#E8ECF1";
    private const string SectionFillColor = "#F1F3F6";

    public static void Save(ExportDocument doc, ExportHeader header, string path)
    {
        using var workbook = Build(doc, header);
        workbook.SaveAs(path);
    }

    public static XLWorkbook Build(ExportDocument doc, ExportHeader header)
    {
        var workbook = new XLWorkbook();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sheet in doc.Sheets)
        {
            if (sheet.Sections is { Count: > 0 })
                WriteSummarySheet(workbook, taken, doc, header, sheet.Sections);
            if (sheet.Columns.Count > 0 || sheet.Sections is not { Count: > 0 })
                WriteTableSheet(workbook, taken, doc, header, sheet);
        }

        if (workbook.Worksheets.Count == 0)
            WriteTableSheet(workbook, taken, doc, header, new ExportSheet(doc.Title, Array.Empty<ExportColumn>(), Array.Empty<object>()));

        workbook.FullCalculationOnLoad = true; // SUBTOTAL cells carry no cached value
        return workbook;
    }

    private static void WriteTableSheet(XLWorkbook wb, ISet<string> taken, ExportDocument doc, ExportHeader header, ExportSheet sheet)
    {
        var ws = wb.Worksheets.Add(ExportFileName.UniqueSheetName(sheet.Name, taken));
        WriteHeaderBlock(ws, doc, header);

        var cols = sheet.Columns;
        var headerRow = TableHeaderRow;
        for (var c = 0; c < cols.Count; c++)
        {
            var cell = ws.Cell(headerRow, c + 1);
            cell.Value = cols[c].Header;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderFillColor);
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            if (ExportFormatting.IsNumeric(cols[c].Kind)) cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        var rows = sheet.Rows;
        var firstData = headerRow + 1;
        var lastData = headerRow + rows.Count;

        for (var r = 0; r < rows.Count; r++)
            for (var c = 0; c < cols.Count; c++)
                WriteValue(ws.Cell(firstData + r, c + 1), cols[c].Kind, cols[c].Value(rows[r]));

        for (var c = 0; c < cols.Count; c++)
        {
            if (rows.Count > 0)
                ws.Range(firstData, c + 1, lastData, c + 1).Style.NumberFormat.Format = NumberFormatFor(cols[c].Kind);
            ws.Column(c + 1).Width = ColumnWidth(cols[c], rows);
        }

        if (cols.Count > 0)
        {
            if (rows.Count == 0)
            {
                var empty = ws.Cell(firstData, 1);
                empty.Value = NoRecordsText;
                empty.Style.Font.Italic = true;
            }
            else
            {
                ws.Range(headerRow, 1, lastData, cols.Count).SetAutoFilter();
                WriteTotalsRow(ws, cols, firstData, lastData);
            }
            ws.SheetView.FreezeRows(headerRow);
        }
    }

    private static void WriteTotalsRow(IXLWorksheet ws, IReadOnlyList<ExportColumn> cols, int firstData, int lastData)
    {
        if (!ExportTotals.HasAny(cols)) return;
        var totalRow = lastData + 1;
        var rowStyle = ws.Range(totalRow, 1, totalRow, cols.Count).Style;
        rowStyle.Font.Bold = true;
        rowStyle.Border.TopBorder = XLBorderStyleValues.Thin;

        for (var c = 0; c < cols.Count; c++)
        {
            if (cols[c].Total == ExportTotal.None) continue;
            var fn = cols[c].Total == ExportTotal.Sum ? SubtotalSum : SubtotalCount;
            var colLetter = ws.Cell(firstData, c + 1).Address.ColumnLetter;
            var cell = ws.Cell(totalRow, c + 1);
            cell.FormulaA1 = $"SUBTOTAL({fn},{colLetter}{firstData}:{colLetter}{lastData})";
            cell.Style.NumberFormat.Format = cols[c].Total == ExportTotal.Count
                ? ExportFormatting.XlsxIntegerFormat
                : NumberFormatFor(cols[c].Kind);
        }

        if (cols[0].Total == ExportTotal.None) ws.Cell(totalRow, 1).Value = ExportTotals.TotalLabel;
    }

    private static void WriteSummarySheet(XLWorkbook wb, ISet<string> taken, ExportDocument doc, ExportHeader header,
        IReadOnlyList<ExportSection> sections)
    {
        var ws = wb.Worksheets.Add(ExportFileName.UniqueSheetName(SummarySheetName, taken));
        WriteHeaderBlock(ws, doc, header);

        var row = TableHeaderRow;
        foreach (var section in sections)
        {
            var title = ws.Range(row, 1, row, 2);
            title.Merge();
            title.Value = section.Title;
            title.Style.Font.Bold = true;
            title.Style.Fill.BackgroundColor = XLColor.FromHtml(SectionFillColor);
            row++;
            foreach (var (label, value) in section.Items)
            {
                ws.Cell(row, 1).Value = label;
                var v = ws.Cell(row, 2);
                v.Value = value;
                v.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                row++;
            }
            row++;
        }
        ws.Column(1).Width = 36;
        ws.Column(2).Width = 22;
    }

    private static void WriteHeaderBlock(IXLWorksheet ws, ExportDocument doc, ExportHeader header)
    {
        var name = ws.Cell(BusinessNameRow, 1);
        name.Value = header.BusinessName;
        name.Style.Font.Bold = true;
        name.Style.Font.FontSize = BusinessNameFontSize;

        if (!string.IsNullOrWhiteSpace(header.Gstin)) ws.Cell(GstinRow, 1).Value = $"GSTIN: {header.Gstin}";

        var title = ws.Cell(TitleRow, 1);
        title.Value = doc.Title;
        title.Style.Font.Bold = true;
        title.Style.Font.FontSize = TitleFontSize;

        if (doc.Filters.Count > 0) ws.Cell(FilterRow, 1).Value = ExportFormatting.FormatFilters(doc.Filters);
        ws.Cell(GeneratedRow, 1).Value =
            ExportFormatting.FormatGenerated(header.GeneratedAt, header.GeneratedBy, ExportLimits.IstSuffix);
    }

    private static void WriteValue(IXLCell cell, ExportCellKind kind, object? value)
    {
        switch (kind)
        {
            case ExportCellKind.Integer:
            case ExportCellKind.Decimal:
            case ExportCellKind.Currency:
                if (ExportFormatting.ToDecimal(value) is { } n) cell.Value = n;
                break;
            case ExportCellKind.Percent:
                if (ExportFormatting.ToDecimal(value) is { } p) cell.Value = p / 100m;
                break;
            case ExportCellKind.Date:
                if (ExportFormatting.ToDate(value) is { } d) cell.Value = d.Date;
                break;
            case ExportCellKind.DateTime:
                if (ExportFormatting.ToDate(value) is { } dt) cell.Value = dt;
                break;
            default:
                var text = ExportFormatting.FormatCell(kind, value);
                if (text.Length > 0) cell.Value = text;
                break;
        }
    }

    public static string NumberFormatFor(ExportCellKind kind) => kind switch
    {
        ExportCellKind.Currency => ExportFormatting.XlsxCurrencyFormat,
        ExportCellKind.Integer => ExportFormatting.XlsxIntegerFormat,
        ExportCellKind.Decimal => ExportFormatting.XlsxDecimalFormat,
        ExportCellKind.Percent => ExportFormatting.XlsxPercentFormat,
        ExportCellKind.Date => ExportFormatting.XlsxDateFormat,
        ExportCellKind.DateTime => ExportFormatting.XlsxDateTimeFormat,
        _ => "@",
    };

    private static double ColumnWidth(ExportColumn col, IReadOnlyList<object> rows)
    {
        if (col.WidthHint > 0) return col.WidthHint;
        var widest = col.Header.Length;
        for (var i = 0; i < Math.Min(rows.Count, WidthSampleRows); i++)
            widest = Math.Max(widest, ExportFormatting.FormatCell(col.Kind, col.Value(rows[i])).Length);
        return Math.Clamp(widest + WidthPadding, MinColumnWidth, MaxColumnWidth);
    }
}
