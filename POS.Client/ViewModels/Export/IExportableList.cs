using POS.Client.Services.Export;

namespace POS.Client.ViewModels.Export;

/// <summary>
/// Implemented by every list / report screen that can be exported to Excel or PDF. The export
/// engine re-queries the screen's own list API page by page using the filters that were active
/// when the export started, so the server applies the user's store scope exactly as on screen.
/// </summary>
public interface IExportableList
{
    /// <summary>True when the user holds the export permission for this screen.</summary>
    bool CanExport { get; }

    /// <summary>Report title printed in the file header (e.g. "Sales Report").</summary>
    string ExportTitle { get; }

    /// <summary>Columns of the exported table; empty for section-only reports (Day Book).</summary>
    IReadOnlyList<ExportColumn> ExportColumns { get; }

    /// <summary>Label/value pairs describing the active filters (period, store, status...).</summary>
    IReadOnlyList<(string, string)> ExportFilterSummary();

    /// <summary>Fetches one page using the filter snapshot taken by <see cref="BeginExport"/>.</summary>
    Task<ExportPage> FetchExportPageAsync(int page, int pageSize, CancellationToken ct);

    /// <summary>Card-style summary blocks (valid after the first page was fetched).</summary>
    IReadOnlyList<ExportSection> ExportSections() => Array.Empty<ExportSection>();

    /// <summary>Called once before the first page: freeze the current filters for the whole export.</summary>
    void BeginExport() { }

    /// <summary>File-name prefix; defaults to the slugified title.</summary>
    string ExportFileSlug => ExportFileName.Sanitize(ExportTitle);

    /// <summary>Scope part of the file name (store name, "AllStores"...), or null.</summary>
    string? ExportScope => null;

    /// <summary>Period part of the file name, or null when the screen has no date range.</summary>
    (DateTime From, DateTime To)? ExportPeriod => null;
}
