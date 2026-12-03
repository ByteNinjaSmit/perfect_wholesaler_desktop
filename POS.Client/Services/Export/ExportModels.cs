namespace POS.Client.Services.Export;

/// <summary>How a cell is typed in Excel and formatted in the PDF.</summary>
public enum ExportCellKind { Text, Integer, Decimal, Currency, Percent, Date, DateTime, Boolean }

/// <summary>Footer aggregate for a column.</summary>
public enum ExportTotal { None, Sum, Count }

/// <summary>Csv is opt-in per screen (plain data, no letterhead) — see <c>ReportListViewModel.SupportsCsvExport</c>.</summary>
public enum ExportFileType { Excel, Pdf, Csv }

/// <summary>
/// One column of an export table. <see cref="Value"/> receives the row object handed back by
/// <c>IExportableList.FetchExportPageAsync</c>. <see cref="ExportCellKind.Percent"/> values are in
/// percent points (12.5 means 12.5%).
/// </summary>
public sealed record ExportColumn(string Header, Func<object, object?> Value,
    ExportCellKind Kind = ExportCellKind.Text, ExportTotal Total = ExportTotal.None, double WidthHint = 0);

/// <summary>A titled label/value block (card-style reports such as Day Book and Profit).</summary>
public sealed record ExportSection(string Title, IReadOnlyList<(string Label, string Value)> Items);

public sealed record ExportSheet(string Name, IReadOnlyList<ExportColumn> Columns, IReadOnlyList<object> Rows,
    IReadOnlyList<ExportSection>? Sections = null);

public sealed record ExportDocument(string Title, string FileSlug, IReadOnlyList<(string Label, string Value)> Filters,
    IReadOnlyList<ExportSheet> Sheets);

/// <summary>Business letterhead + audit stamp printed at the top of every export.</summary>
public sealed record ExportHeader(string BusinessName, string Gstin, string GeneratedBy, DateTime GeneratedAt);

/// <summary>One fetched page; <see cref="TotalCount"/> is the server's total for the whole filter.</summary>
public sealed record ExportPage(IReadOnlyList<object> Rows, int TotalCount);

public sealed record ExportProgress(int Fetched, int Total);

public sealed record ExportLoadResult(IReadOnlyList<object> Rows, int TotalCount, bool Truncated);

public enum ExportStatus { Saved, Cancelled, Failed }

public sealed record ExportOutcome(ExportStatus Status, string? Path = null, int RowCount = 0, string? Message = null)
{
    public bool Succeeded => Status == ExportStatus.Saved;
}
