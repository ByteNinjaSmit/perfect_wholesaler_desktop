using POS.Client.Services.Export;
using Xunit;

namespace POS.Client.Tests.Export;

public class ExportFormattingTests
{
    [Fact]
    public void FormatInr_UsesIndianGrouping()
    {
        Assert.Equal("₹12,34,567.50", ExportFormatting.FormatInr(1234567.5m));
        Assert.Equal("₹0.00", ExportFormatting.FormatInr(0m));
        Assert.Equal("-₹1,234.00", ExportFormatting.FormatInr(-1234m));
    }

    [Fact]
    public void FormatCell_RendersEachKind()
    {
        Assert.Equal("₹1,00,000.00", ExportFormatting.FormatCell(ExportCellKind.Currency, 100000m));
        Assert.Equal("1,234", ExportFormatting.FormatCell(ExportCellKind.Integer, 1234));
        Assert.Equal("12.50%", ExportFormatting.FormatCell(ExportCellKind.Percent, 12.5m));
        Assert.Equal("21-11-2026", ExportFormatting.FormatCell(ExportCellKind.Date, new DateTime(2026, 11, 21, 15, 45, 0)));
        Assert.Equal("21-11-2026 03:45 PM", ExportFormatting.FormatCell(ExportCellKind.DateTime, new DateTime(2026, 11, 21, 15, 45, 0)));
        Assert.Equal("Yes", ExportFormatting.FormatCell(ExportCellKind.Boolean, true));
        Assert.Equal(string.Empty, ExportFormatting.FormatCell(ExportCellKind.Currency, null));
    }

    [Fact]
    public void FormatGenerated_IncludesIstAndUser()
    {
        var text = ExportFormatting.FormatGenerated(new DateTime(2026, 11, 21, 15, 45, 0), "Asha", "IST");
        Assert.Equal("Generated 21-11-2026 03:45 PM IST by Asha", text);
    }
}

public class ExportFileNameTests
{
    [Fact]
    public void Sanitize_StripsInvalidCharsAndSpaces()
    {
        Assert.Equal("Sales-Report", ExportFileName.Sanitize("  Sales  Report "));
        Assert.Equal("abcd", ExportFileName.Sanitize("a:b/c*d"));
        Assert.Equal(string.Empty, ExportFileName.Sanitize("   "));
    }

    [Fact]
    public void Build_ComposesSlugScopePeriodAndStamp()
    {
        var name = ExportFileName.Build("Sales Report", "All Stores",
            new DateTime(2026, 11, 1), new DateTime(2026, 11, 21), new DateTime(2026, 11, 21, 15, 45, 0), "xlsx");
        Assert.Equal("Sales-Report_All-Stores_20261101-20261121_20261121-1545.xlsx", name);
    }

    [Fact]
    public void Build_SkipsMissingParts()
    {
        var name = ExportFileName.Build("Items", null, null, null, new DateTime(2026, 11, 21, 9, 5, 0), ".pdf");
        Assert.Equal("Items_20261121-0905.pdf", name);
    }

    [Fact]
    public void SheetNames_AreSanitisedTruncatedAndUnique()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var first = ExportFileName.UniqueSheetName("Sales/Report: [Q1] with a very very long title", taken);
        var second = ExportFileName.UniqueSheetName("Sales/Report: [Q1] with a very very long title", taken);

        Assert.True(first.Length <= ExportFileName.MaxSheetNameLength);
        Assert.True(second.Length <= ExportFileName.MaxSheetNameLength);
        Assert.NotEqual(first, second);
        Assert.DoesNotContain('/', first);
        Assert.DoesNotContain(':', first);
    }
}

public class ExportPageLoopTests
{
    private static Func<int, CancellationToken, Task<ExportPage>> FakeApi(int total, List<int> requestedPages)
        => (page, _) =>
        {
            requestedPages.Add(page);
            var from = (page - 1) * 100;
            var rows = Enumerable.Range(from, Math.Max(0, Math.Min(100, total - from))).Cast<object>().ToList();
            return Task.FromResult(new ExportPage(rows, total));
        };

    [Fact]
    public async Task LoadsEveryPage_AndStopsAtTotalCount()
    {
        var pages = new List<int>();
        var result = await ExportPageLoop.LoadAllAsync(FakeApi(234, pages), maxRows: 50_000);

        Assert.Equal(234, result.Rows.Count);
        Assert.Equal(new[] { 1, 2, 3 }, pages);
        Assert.False(result.Truncated);
    }

    [Fact]
    public async Task StopsAtTheRowCap_WhenAccepted()
    {
        var pages = new List<int>();
        var result = await ExportPageLoop.LoadAllAsync(FakeApi(1000, pages), maxRows: 250, confirmOverCap: (_, _) => true);

        Assert.Equal(250, result.Rows.Count);
        Assert.True(result.Truncated);
        Assert.Equal(1000, result.TotalCount);
        Assert.Equal(new[] { 1, 2, 3 }, pages);
    }

    [Fact]
    public async Task DecliningTheCap_Cancels()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            ExportPageLoop.LoadAllAsync(FakeApi(1000, new List<int>()), maxRows: 250, confirmOverCap: (_, _) => false));
    }

    [Fact]
    public async Task UnpagedApi_ReturningEverythingOnce_IsOnePage()
    {
        var rows = Enumerable.Range(0, 40).Cast<object>().ToList();
        var calls = 0;
        var result = await ExportPageLoop.LoadAllAsync((_, _) => { calls++; return Task.FromResult(new ExportPage(rows, rows.Count)); }, 50_000);

        Assert.Equal(1, calls);
        Assert.Equal(40, result.Rows.Count);
    }

    [Fact]
    public async Task EmptyResult_IsOnePageWithNoRows()
    {
        var result = await ExportPageLoop.LoadAllAsync((_, _) => Task.FromResult(new ExportPage(Array.Empty<object>(), 0)), 50_000);
        Assert.Empty(result.Rows);
    }

    [Fact]
    public async Task Cancel_BetweenPages_ThrowsAndStopsFetching()
    {
        using var cts = new CancellationTokenSource();
        var pages = new List<int>();
        var api = FakeApi(1000, pages);
        var progress = new SyncProgress(p => { if (p.Fetched >= 100) cts.Cancel(); });

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            ExportPageLoop.LoadAllAsync(api, 50_000, progress: progress, ct: cts.Token));
        Assert.Equal(new[] { 1 }, pages);
    }

    [Fact]
    public async Task FailingPage_ReportsPageNumber()
    {
        Task<ExportPage> Api(int page, CancellationToken _) =>
            page == 2 ? throw new InvalidOperationException("boom") : Task.FromResult(new ExportPage(Enumerable.Range(0, 100).Cast<object>().ToList(), 300));

        var ex = await Assert.ThrowsAsync<ExportPageException>(() => ExportPageLoop.LoadAllAsync(Api, 50_000));
        Assert.Equal(2, ex.Page);
        Assert.Contains("page 2", ex.Message);
    }

    [Fact]
    public async Task ReportsProgress_AgainstTheCappedTarget()
    {
        var seen = new List<ExportProgress>();
        await ExportPageLoop.LoadAllAsync(FakeApi(300, new List<int>()), 50_000, progress: new SyncProgress(seen.Add));

        Assert.Equal(new ExportProgress(300, 300), seen[^1]);
        Assert.Equal(3, seen.Count);
    }

    private sealed class SyncProgress : IProgress<ExportProgress>
    {
        private readonly Action<ExportProgress> _onReport;
        public SyncProgress(Action<ExportProgress> onReport) => _onReport = onReport;
        public void Report(ExportProgress value) => _onReport(value);
    }
}

public class ExportTotalsTests
{
    private sealed record Row(decimal Amount, string Name);

    private static readonly IReadOnlyList<ExportColumn> Columns = ExportColumnBuilder.For<Row>()
        .Text("Name", r => r.Name)
        .Currency("Amount", r => r.Amount, ExportTotal.Sum)
        .Integer("Count", r => r.Name, ExportTotal.Count)
        .Build();

    [Fact]
    public void SumAndCount_AreComputedOverAllRows()
    {
        var rows = new object[] { new Row(10.5m, "a"), new Row(20m, "b"), new Row(5m, string.Empty) };
        var totals = ExportTotals.Compute(Columns, rows);

        Assert.Null(totals[0]);
        Assert.Equal(35.5m, totals[1]);
        Assert.Equal(2, totals[2]);
    }

    [Fact]
    public void Builder_WrapsTypedSelectors()
    {
        Assert.Equal("Amount", Columns[1].Header);
        Assert.Equal(ExportCellKind.Currency, Columns[1].Kind);
        Assert.Equal(7m, Columns[1].Value(new Row(7m, "x")));
    }
}
