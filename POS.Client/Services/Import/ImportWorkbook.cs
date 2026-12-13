using System.Globalization;
using System.IO;
using System.Text;
using ClosedXML.Excel;
using POS.Client.Constants;
using POS.Client.Models;

namespace POS.Client.Services.Import;

/// <summary>Layout of one import workbook: sheet name, columns, row cap and template notes.</summary>
public sealed record ImportSheet(
    string SheetName,
    IReadOnlyList<ImportColumn> Columns,
    int MaxDataRows,
    IReadOnlyList<string> Notes);

/// <summary>Turns one row into a typed record, or explains why it cannot.</summary>
public delegate bool ImportRowParser<TRow>(ImportRowReader row, out TRow? parsed, out string? error) where TRow : class;

/// <summary>
/// The .xlsx plumbing shared by every import: open the file, map headers (with aliases), validate the
/// required columns, walk the data rows, and write the matching downloadable template.
/// </summary>
public static class ImportWorkbook
{
    private const string HeaderFillColor = "#E8ECF1";
    private const string RequiredFillColor = "#FFF3CD";
    private const int HeaderRow = 1;
    private const int ExampleRow = 2;

    /// <summary>Opens the workbook at <paramref name="path"/> and hands the stream to <paramref name="parse"/>.</summary>
    public static T ReadFile<T>(string path, Func<Stream, T> parse)
    {
        try
        {
            // FileShare.ReadWrite: the user may still have the workbook open in Excel.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return parse(stream);
        }
        catch (IOException ex)
        {
            throw new InvalidDataException($"Could not read the file: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Parses every non-blank data row. Rows the parser rejects land in <paramref name="result"/>.
    /// Throws <see cref="InvalidDataException"/> for an unreadable workbook or missing required columns.
    /// </summary>
    public static IReadOnlyList<TRow> Parse<TRow>(Stream workbook, ImportSheet sheet, ImportResult result,
                                                  ImportRowParser<TRow> parser) where TRow : class
    {
        XLWorkbook wb;
        try { wb = new XLWorkbook(workbook); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidDataException("This is not a valid .xlsx workbook.", ex);
        }

        using (wb)
        {
            var ws = wb.Worksheets.FirstOrDefault(w => w.Name.Equals(sheet.SheetName, StringComparison.OrdinalIgnoreCase))
                     ?? wb.Worksheets.FirstOrDefault()
                     ?? throw new InvalidDataException("The workbook has no sheets.");

            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            if (lastRow < HeaderRow) throw new InvalidDataException("The sheet is empty.");

            var map = MapHeaders(ws.Row(HeaderRow), sheet.Columns);
            ValidateHeaders(map, sheet.Columns);

            var rows = new List<TRow>();
            for (var r = HeaderRow + 1; r <= lastRow; r++)
            {
                var reader = new ImportRowReader(ws.Row(r), map);
                if (reader.IsBlank) continue;

                result.TotalRows++;
                if (result.TotalRows > sheet.MaxDataRows)
                    throw new InvalidDataException(
                        $"The sheet has more than {sheet.MaxDataRows} data rows. Split it into smaller files.");

                if (parser(reader, out var row, out var error)) rows.Add(row!);
                else result.Issues.Add(new ImportIssue(r, error!));
            }
            return rows;
        }
    }

    private static Dictionary<string, int> MapHeaders(IXLRow headerRow, IReadOnlyList<ImportColumn> columns)
    {
        var lookup = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var col in columns)
        {
            lookup[Normalize(col.Header)] = col.Key;
            foreach (var alias in col.Aliases) lookup[Normalize(alias)] = col.Key;
        }

        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var cell in headerRow.CellsUsed())
        {
            if (lookup.TryGetValue(Normalize(cell.GetString()), out var key))
                map.TryAdd(key, cell.Address.ColumnNumber);
        }
        return map;
    }

    private static void ValidateHeaders(IReadOnlyDictionary<string, int> map, IReadOnlyList<ImportColumn> columns)
    {
        var missing = columns
            .Where(c => c.Rule == ImportColumnRule.Required && !map.ContainsKey(c.Key))
            .Select(c => c.Header)
            .ToList();

        var identifiers = columns.Where(c => c.Rule == ImportColumnRule.Identifier).ToList();
        if (identifiers.Count > 0 && !identifiers.Any(c => map.ContainsKey(c.Key)))
            missing.Insert(0, string.Join(" or ", identifiers.Select(c => c.Header)));

        if (missing.Count > 0)
            throw new InvalidDataException(
                $"Missing required column(s): {string.Join(", ", missing)}. Use \"Download Template\" for the expected layout.");
    }

    private static string Normalize(string header)
    {
        var sb = new StringBuilder(header.Length);
        foreach (var ch in header)
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    // ── Template ──────────────────────────────────────────────────

    public static void WriteTemplate(string path, ImportSheet sheet)
    {
        using var wb = new XLWorkbook();
        WriteDataSheet(wb.Worksheets.Add(sheet.SheetName), sheet.Columns);
        WriteInstructionsSheet(wb.Worksheets.Add(ImportDefaults.InstructionsSheetName), sheet);
        wb.SaveAs(path);
    }

    private static void WriteDataSheet(IXLWorksheet ws, IReadOnlyList<ImportColumn> cols)
    {
        for (var i = 0; i < cols.Count; i++)
        {
            var col = i + 1;
            var header = ws.Cell(HeaderRow, col);
            header.Value = cols[i].Header;
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml(
                cols[i].Rule == ImportColumnRule.Optional ? HeaderFillColor : RequiredFillColor);
            header.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

            var example = ws.Cell(ExampleRow, col);
            if (cols[i].Rule == ImportColumnRule.Identifier)
            {
                example.SetValue(cols[i].Example);                       // text: keep leading zeros
                example.Style.NumberFormat.Format = "@";
            }
            else example.SetValue(decimal.Parse(cols[i].Example, CultureInfo.InvariantCulture));

            ws.Column(col).Width = Math.Max(cols[i].Header.Length + 4, 14);
        }
        ws.SheetView.FreezeRows(HeaderRow);
    }

    private static void WriteInstructionsSheet(IXLWorksheet ws, ImportSheet sheet)
    {
        string[] heads = { "Column", "Rule", "Description" };
        for (var i = 0; i < heads.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = heads[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderFillColor);
        }

        var row = 2;
        foreach (var col in sheet.Columns)
        {
            ws.Cell(row, 1).Value = col.Header;
            ws.Cell(row, 2).Value = col.Rule switch
            {
                ImportColumnRule.Required   => "Required",
                ImportColumnRule.Identifier => "Barcode or ProductName",
                _                           => "Optional",
            };
            ws.Cell(row, 3).Value = col.Description;
            row++;
        }

        row++;
        foreach (var note in sheet.Notes) ws.Cell(row++, 1).Value = note;
        ws.Column(1).Width = 20;
        ws.Column(2).Width = 24;
        ws.Column(3).Width = 80;
    }
}
