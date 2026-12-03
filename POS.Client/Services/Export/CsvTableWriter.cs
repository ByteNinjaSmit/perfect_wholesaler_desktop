using System.Globalization;
using System.IO;

namespace POS.Client.Services.Export;

/// <summary>
/// Plain CSV of an export's first sheet: one header row, then one line per row. No letterhead
/// or totals, so the file imports cleanly into other tools (bulk messaging, contact lists).
/// Numbers are written raw (invariant, no grouping); text goes through <see cref="CsvWriter"/>
/// (UTF-8 BOM + formula-injection guard).
/// </summary>
public static class CsvTableWriter
{
    public static byte[] Build(ExportDocument doc)
    {
        var sheet = doc.Sheets.FirstOrDefault();
        if (sheet == null || sheet.Columns.Count == 0)
            return CsvWriter.Write(Array.Empty<string>(), Array.Empty<IEnumerable<string?>>());

        return CsvWriter.Write(
            sheet.Columns.Select(c => c.Header),
            sheet.Rows,
            row => sheet.Columns.Select(c => FormatValue(c.Kind, c.Value(row))));
    }

    public static void Save(ExportDocument doc, string path) => File.WriteAllBytes(path, Build(doc));

    private static string FormatValue(ExportCellKind kind, object? value)
    {
        if (value is null) return string.Empty;
        if (ExportFormatting.IsNumeric(kind))
            return ExportFormatting.ToDecimal(value)?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        return kind == ExportCellKind.Text ? value.ToString() ?? string.Empty : ExportFormatting.FormatCell(kind, value);
    }
}
