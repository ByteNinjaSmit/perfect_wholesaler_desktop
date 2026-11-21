namespace POS.Client.Services.Export;

/// <summary>
/// Pages through a list API until every matching row (up to the cap) is loaded. Pure logic so it
/// can be tested with a fake fetcher. Cancellation is checked between pages and surfaces as
/// <see cref="OperationCanceledException"/> so the caller writes no file.
/// </summary>
public static class ExportPageLoop
{
    public static async Task<ExportLoadResult> LoadAllAsync(
        Func<int, CancellationToken, Task<ExportPage>> fetchPage,
        int maxRows,
        Func<int, int, bool>? confirmOverCap = null,
        IProgress<ExportProgress>? progress = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var first = await FetchAsync(fetchPage, 1, ct);
        var total = Math.Max(first.TotalCount, first.Rows.Count);

        var truncated = total > maxRows;
        if (truncated && confirmOverCap != null && !confirmOverCap(total, maxRows))
            throw new OperationCanceledException("Export cancelled: row limit not accepted.");

        var target = Math.Min(total, maxRows);
        var rows = new List<object>(target);
        rows.AddRange(first.Rows);
        progress?.Report(new ExportProgress(Math.Min(rows.Count, target), target));

        for (var page = 2; rows.Count < target; page++)
        {
            ct.ThrowIfCancellationRequested();
            var next = await FetchAsync(fetchPage, page, ct);
            if (next.Rows.Count == 0) break;
            rows.AddRange(next.Rows);
            progress?.Report(new ExportProgress(Math.Min(rows.Count, target), target));
        }

        if (rows.Count > target) rows.RemoveRange(target, rows.Count - target);
        return new ExportLoadResult(rows, total, truncated);
    }

    private static async Task<ExportPage> FetchAsync(
        Func<int, CancellationToken, Task<ExportPage>> fetchPage, int page, CancellationToken ct)
    {
        try { return await fetchPage(page, ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { throw new ExportPageException(page, ex); }
    }
}

/// <summary>An HTTP / mapping error on a page; aborts the export with the page number in the message.</summary>
public sealed class ExportPageException : Exception
{
    public int Page { get; }

    public ExportPageException(int page, Exception inner)
        : base($"Export failed at page {page}: {inner.Message}", inner) => Page = page;
}
