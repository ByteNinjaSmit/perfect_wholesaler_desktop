namespace POS.Client.Services.Export;

/// <summary>Client-side footer aggregates computed over every exported row (not just one page).</summary>
public static class ExportTotals
{
    public const string TotalLabel = "Total";

    /// <summary>Per column: the sum / count, or null when the column has no total.</summary>
    public static IReadOnlyList<object?> Compute(IReadOnlyList<ExportColumn> columns, IReadOnlyList<object> rows)
    {
        var result = new object?[columns.Count];
        for (var c = 0; c < columns.Count; c++)
        {
            var col = columns[c];
            switch (col.Total)
            {
                case ExportTotal.Sum:
                    decimal sum = 0m;
                    foreach (var row in rows) sum += ExportFormatting.ToDecimal(col.Value(row)) ?? 0m;
                    result[c] = sum;
                    break;
                case ExportTotal.Count:
                    result[c] = rows.Count(r => col.Value(r) is { } v && !(v is string s && s.Length == 0));
                    break;
            }
        }
        return result;
    }

    public static bool HasAny(IReadOnlyList<ExportColumn> columns) => columns.Any(c => c.Total != ExportTotal.None);
}
