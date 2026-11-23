using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services.Export;

/// <summary>
/// Loads EVERY row of a GSTR-1 table (all server pages, never just the screen page) through the
/// shared <see cref="ExportPageLoop"/>, and every GST warning of a period. Page size is capped at the
/// server maximum.
/// </summary>
public sealed class GstTableExporter
{
    private readonly IGstReportService _service;

    public GstTableExporter(IGstReportService service) => _service = service;

    /// <summary>One export page of <paramref name="tableKey"/> mapped to untyped rows.</summary>
    public Task<ExportPage> FetchPageAsync(string tableKey, GstQuery query, int page, int pageSize) => tableKey switch
    {
        GstTableKeys.B2b => FetchAsync<GstB2bRow>(tableKey, query, page, pageSize),
        GstTableKeys.B2cl => FetchAsync<GstB2clRow>(tableKey, query, page, pageSize),
        GstTableKeys.B2cs => FetchAsync<GstB2csRow>(tableKey, query, page, pageSize),
        GstTableKeys.Cdnr => FetchAsync<GstCdnrRow>(tableKey, query, page, pageSize),
        GstTableKeys.Cdnur => FetchAsync<GstCdnurRow>(tableKey, query, page, pageSize),
        GstTableKeys.Nil => FetchAsync<GstNilRow>(tableKey, query, page, pageSize),
        GstTableKeys.Docs => FetchAsync<DocsIssuedRow>(tableKey, query, page, pageSize),
        _ => throw new NotSupportedException($"Unknown GST table '{tableKey}'."),
    };

    /// <summary>Every row of the table (up to <paramref name="maxRows"/>).</summary>
    public Task<ExportLoadResult> LoadAllAsync(string tableKey, GstQuery query,
        int maxRows = ExportLimits.MaxRowsExcel, Func<int, int, bool>? confirmOverCap = null,
        IProgress<ExportProgress>? progress = null, CancellationToken ct = default) =>
        ExportPageLoop.LoadAllAsync(
            (page, _) => FetchPageAsync(tableKey, query, page, GstApiLimits.MaxPageLimit),
            maxRows, confirmOverCap, progress, ct);

    /// <summary>Typed columns of the table for the shared Excel/PDF export engine.</summary>
    public static IReadOnlyList<ExportColumn> ColumnsFor(string tableKey) => tableKey switch
    {
        GstTableKeys.B2cl => new ExportColumnBuilder<GstB2clRow>()
            .Text("Invoice No", r => r.InvoiceNo).Text("Date", r => GstOfflineCsv.FormatDate(r.InvoiceDate))
            .Currency("Value", r => r.InvoiceValue, ExportTotal.Sum)
            .Text("Place of Supply", r => GstOfflineCsv.FormatPos(r.Pos, r.PosName))
            .Percent("Rate", r => r.Rate)
            .Currency("Taxable Value", r => r.TaxableValue, ExportTotal.Sum)
            .Currency("IGST", r => r.Iamt, ExportTotal.Sum).Currency("Cess", r => r.Cess, ExportTotal.Sum).Build(),
        GstTableKeys.B2cs => new ExportColumnBuilder<GstB2csRow>()
            .Text("Type", r => r.Type).Text("Place of Supply", r => GstOfflineCsv.FormatPos(r.Pos, r.PosName))
            .Percent("Rate", r => r.Rate)
            .Currency("Taxable Value", r => r.TaxableValue, ExportTotal.Sum)
            .Currency("IGST", r => r.Iamt, ExportTotal.Sum).Currency("CGST", r => r.Camt, ExportTotal.Sum)
            .Currency("SGST", r => r.Samt, ExportTotal.Sum).Currency("Cess", r => r.Cess, ExportTotal.Sum).Build(),
        GstTableKeys.Cdnr => new ExportColumnBuilder<GstCdnrRow>()
            .Text("GSTIN", r => r.Ctin).Text("Receiver Name", r => r.ReceiverName).Text("Note No", r => r.NoteNo)
            .Text("Note Date", r => GstOfflineCsv.FormatDate(r.NoteDate)).Text("Type", r => r.NoteType)
            .Text("Place of Supply", r => GstOfflineCsv.FormatPos(r.Pos, r.PosName))
            .Currency("Note Value", r => r.NoteValue, ExportTotal.Sum)
            .Percent("Rate", r => r.Rate)
            .Currency("Taxable Value", r => r.TaxableValue, ExportTotal.Sum)
            .Currency("IGST", r => r.Iamt, ExportTotal.Sum).Currency("CGST", r => r.Camt, ExportTotal.Sum)
            .Currency("SGST", r => r.Samt, ExportTotal.Sum).Currency("Cess", r => r.Cess, ExportTotal.Sum).Build(),
        GstTableKeys.Cdnur => new ExportColumnBuilder<GstCdnurRow>()
            .Text("UR Type", r => r.UrType).Text("Note No", r => r.NoteNo)
            .Text("Note Date", r => GstOfflineCsv.FormatDate(r.NoteDate)).Text("Type", r => r.NoteType)
            .Text("Place of Supply", r => GstOfflineCsv.FormatPos(r.Pos, r.PosName))
            .Currency("Note Value", r => r.NoteValue, ExportTotal.Sum)
            .Percent("Rate", r => r.Rate)
            .Currency("Taxable Value", r => r.TaxableValue, ExportTotal.Sum)
            .Currency("IGST", r => r.Iamt, ExportTotal.Sum).Currency("CGST", r => r.Camt, ExportTotal.Sum)
            .Currency("SGST", r => r.Samt, ExportTotal.Sum).Currency("Cess", r => r.Cess, ExportTotal.Sum).Build(),
        GstTableKeys.Nil => new ExportColumnBuilder<GstNilRow>()
            .Text("Description", r => r.Description)
            .Currency("Nil Rated", r => r.NilAmount, ExportTotal.Sum)
            .Currency("Exempted", r => r.ExemptAmount, ExportTotal.Sum)
            .Currency("Non-GST", r => r.NonGstAmount, ExportTotal.Sum).Build(),
        GstTableKeys.Docs => new ExportColumnBuilder<DocsIssuedRow>()
            .Text("Nature of Document", r => r.Nature).Text("From", r => r.From).Text("To", r => r.To)
            .Integer("Total", r => r.Totnum, ExportTotal.Sum).Integer("Cancelled", r => r.Cancel, ExportTotal.Sum)
            .Integer("Net Issued", r => r.NetIssue, ExportTotal.Sum).Build(),
        _ => new ExportColumnBuilder<GstB2bRow>()
            .Text("GSTIN", r => r.Ctin).Text("Receiver Name", r => r.ReceiverName).Text("Invoice No", r => r.InvoiceNo)
            .Text("Date", r => GstOfflineCsv.FormatDate(r.InvoiceDate))
            .Currency("Value", r => r.InvoiceValue, ExportTotal.Sum)
            .Text("Place of Supply", r => GstOfflineCsv.FormatPos(r.Pos, r.PosName))
            .Percent("Rate", r => r.Rate)
            .Currency("Taxable Value", r => r.TaxableValue, ExportTotal.Sum)
            .Currency("IGST", r => r.Iamt, ExportTotal.Sum).Currency("CGST", r => r.Camt, ExportTotal.Sum)
            .Currency("SGST", r => r.Samt, ExportTotal.Sum).Currency("Cess", r => r.Cess, ExportTotal.Sum).Build(),
    };

    private async Task<ExportPage> FetchAsync<T>(string tableKey, GstQuery query, int page, int pageSize)
    {
        var res = await _service.GetTableAsync<T>(tableKey, query, page, GstApiLimits.ClampLimit(pageSize));
        var rows = res?.Data?.Cast<object>().ToList() ?? new List<object>();
        return new ExportPage(rows, res?.Pagination?.Total ?? 0);
    }
}

/// <summary>Pages through every GST warning of a period (server page size is capped at 100).</summary>
public static class GstWarningsPager
{
    public sealed record Result(IReadOnlyList<GstWarning> Warnings, GstWarningCounts Counts);

    public static async Task<Result> LoadAllAsync(
        Func<int, int, Task<GstWarningsResponse?>> fetchPage,
        int maxRows = GstApiLimits.MaxWarningRows)
    {
        var all = new List<GstWarning>();
        var counts = new GstWarningCounts();
        for (var page = 1; all.Count < maxRows; page++)
        {
            var res = await fetchPage(page, GstApiLimits.MaxPageLimit);
            if (res == null) break;
            if (page == 1 && res.Counts != null) counts = res.Counts;
            if (res.Data == null || res.Data.Count == 0) break;
            all.AddRange(res.Data);
            var total = res.Pagination?.Total ?? 0;
            var hasNext = res.Pagination?.HasNext ?? false;
            if (total > 0 ? all.Count >= total : !hasNext) break;
        }
        if (all.Count > maxRows) all.RemoveRange(maxRows, all.Count - maxRows);
        return new Result(all, counts);
    }
}
