using System.Globalization;
using ClosedXML.Excel;

namespace POS.Client.Services.Import;

/// <summary>Reads the cells of one data row by column key.</summary>
public sealed class ImportRowReader
{
    private readonly IXLRow _row;
    private readonly IReadOnlyDictionary<string, int> _columns;

    public ImportRowReader(IXLRow row, IReadOnlyDictionary<string, int> columns)
    {
        _row = row;
        _columns = columns;
    }

    public int RowNumber => _row.RowNumber();

    public bool IsBlank =>
        _columns.Values.All(c => _row.Cell(c).IsEmpty() || string.IsNullOrWhiteSpace(_row.Cell(c).GetString()));

    public string? Text(string key)
    {
        if (!_columns.TryGetValue(key, out var col)) return null;
        var cell = _row.Cell(col);
        if (cell.IsEmpty()) return null;

        // Barcodes typed as numbers arrive as doubles: render without exponent / trailing ".0".
        if (cell.DataType == XLDataType.Number)
            return ((decimal)cell.GetDouble()).ToString("0.##########", CultureInfo.InvariantCulture);

        var text = cell.GetString().Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>The number in the cell, or null when absent; a bad or missing-but-required value adds to <paramref name="problems"/>.</summary>
    public decimal? Number(string key, ICollection<string> problems, bool required = false)
    {
        if (!_columns.TryGetValue(key, out var col))
            return null;

        var cell = _row.Cell(col);
        if (cell.IsEmpty() || string.IsNullOrWhiteSpace(cell.GetString()))
        {
            if (required) problems.Add($"{key} is empty");
            return null;
        }

        if (cell.DataType == XLDataType.Number)
            return (decimal)cell.GetDouble();

        var text = cell.GetString().Replace("%", string.Empty).Replace(",", string.Empty).Trim();
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            return value;

        problems.Add($"{key} \"{cell.GetString().Trim()}\" is not a number");
        return null;
    }
}
