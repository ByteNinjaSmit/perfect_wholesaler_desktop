using System.Globalization;
using System.Text;
using System.Text.Json;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Helpers;
using POS.Client.Services.Export;
using POS.Client.Services.Interfaces;
using Xunit;

namespace POS.Client.Tests.Gst;

/// <summary>Pure parts of the GST export fixes: CSV guard, NIL table key, paging, offline formats, focus policy.</summary>
public class GstExportFixTests
{
    // ── CSV formula-injection guard (L4) ───────────────────────────────

    [Theory]
    [InlineData("=SUM(A1:A9)", "'=SUM(A1:A9)")]
    [InlineData("+cmd|' /C calc'!A0", "'+cmd|' /C calc'!A0")]
    [InlineData("-2+3", "'-2+3")]
    [InlineData("@SUM(1)", "'@SUM(1)")]
    [InlineData("\tTabbed", "'\tTabbed")]
    public void CsvSanitize_PrefixesFormulaTriggers(string input, string expected) =>
        Assert.Equal(expected, CsvWriter.Sanitize(input));

    [Theory]
    [InlineData("Acme Traders")]
    [InlineData("a=b")]
    [InlineData("-12.50")]
    [InlineData("+91")]
    [InlineData("18")]
    [InlineData("")]
    public void CsvSanitize_LeavesPlainTextAndNumbersAlone(string input) =>
        Assert.Equal(input, CsvWriter.Sanitize(input));

    [Fact]
    public void CsvSanitize_NullIsEmpty() => Assert.Equal(string.Empty, CsvWriter.Sanitize(null));

    [Fact]
    public void CsvEscape_GuardsThenQuotes()
    {
        Assert.Equal("\"'=1+1,x\"", CsvWriter.Escape("=1+1,x"));
        Assert.Equal("\"'\r=HYPERLINK(\"\"x\"\")\"", CsvWriter.Escape("\r=HYPERLINK(\"x\")"));
    }

    [Fact]
    public void CsvWrite_GuardsEveryCell()
    {
        var bytes = CsvWriter.Write(new[] { "Name", "Amt" }, new[] { new[] { "=evil()", "-5.00" } });
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains("'=evil(),-5.00", text);
    }

    // ── NIL table mapping (M1) ─────────────────────────────────────────

    [Fact]
    public void NilTableKey_IsNilNotExemp()
    {
        Assert.Equal("nil", GstTableKeys.Nil);
        Assert.Contains(GstTableKeys.Options, o => o.Key == "nil");
        Assert.DoesNotContain(GstTableKeys.Options, o => o.Key == "exemp");
    }

    [Fact]
    public void Summary_BindsNilTotalsFromNilKey()
    {
        const string json = """{"b2b":{"count":1},"nil":{"count":4,"txval":250.5}}""";
        var totals = JsonSerializer.Deserialize<Gstr1TableTotals>(json)!;
        Assert.Equal(4, totals.Nil.Count);
        Assert.Equal(250.5m, totals.Nil.Txval);
    }

    // ── Warnings paging (M2) ───────────────────────────────────────────

    [Fact]
    public void ClampLimit_CapsAtServerMax()
    {
        Assert.Equal(100, GstApiLimits.ClampLimit(200));
        Assert.Equal(100, GstApiLimits.ClampLimit(100));
        Assert.Equal(25, GstApiLimits.ClampLimit(25));
        Assert.Equal(1, GstApiLimits.ClampLimit(0));
    }

    [Fact]
    public async Task WarningsPager_PagesWithServerMaxAndLoadsAll()
    {
        var limits = new List<int>();
        var result = await GstWarningsPager.LoadAllAsync((page, limit) =>
        {
            limits.Add(limit);
            return Task.FromResult<GstWarningsResponse?>(WarningPage(250, page, limit));
        });

        Assert.Equal(250, result.Warnings.Count);
        Assert.Equal(3, limits.Count);
        Assert.All(limits, l => Assert.True(l <= GstApiLimits.MaxPageLimit));
        Assert.Equal(7, result.Counts.Error);
    }

    [Fact]
    public async Task WarningsPager_StopsAtSafetyCap()
    {
        var result = await GstWarningsPager.LoadAllAsync(
            (page, limit) => Task.FromResult<GstWarningsResponse?>(WarningPage(1000, page, limit)), maxRows: 150);
        Assert.Equal(150, result.Warnings.Count);
    }

    [Fact]
    public async Task WarningsPager_EmptyOrNullResponseYieldsNothing()
    {
        var none = await GstWarningsPager.LoadAllAsync((_, _) => Task.FromResult<GstWarningsResponse?>(null));
        Assert.Empty(none.Warnings);
        var empty = await GstWarningsPager.LoadAllAsync((p, l) => Task.FromResult<GstWarningsResponse?>(WarningPage(0, p, l)));
        Assert.Empty(empty.Warnings);
    }

    private static GstWarningsResponse WarningPage(int total, int page, int limit)
    {
        var from = (page - 1) * limit;
        var rows = Enumerable.Range(from, Math.Max(0, Math.Min(limit, total - from)))
            .Select(i => new GstWarning { Code = $"W{i}", Severity = "warning" }).ToList();
        return new GstWarningsResponse
        {
            Success = true,
            Data = rows,
            Counts = new GstWarningCounts { Error = 7, Warning = total },
            Pagination = new PaginationMeta
            {
                Page = page, Limit = limit, Total = total,
                TotalPages = (int)Math.Ceiling(total / (double)limit), HasNext = from + rows.Count < total,
            },
        };
    }

    // ── All-pages table load (H2) ──────────────────────────────────────

    [Fact]
    public async Task TableExporter_LoadsEveryPageNotJustTheFirst()
    {
        var service = new FakeGstService(230);
        var exporter = new GstTableExporter(service);

        var loaded = await exporter.LoadAllAsync(GstTableKeys.B2b, new GstQuery());

        Assert.Equal(230, loaded.Rows.Count);
        Assert.False(loaded.Truncated);
        Assert.Equal(3, service.Calls.Count);
        Assert.All(service.Calls, c => Assert.True(c.Limit <= GstApiLimits.MaxPageLimit));
        Assert.All(service.Calls, c => Assert.Equal(GstTableKeys.B2b, c.Table));
        Assert.Equal("INV-229", ((GstB2bRow)loaded.Rows[229]).InvoiceNo);
    }

    [Fact]
    public async Task TableExporter_RequestsNilTableAsNil()
    {
        var service = new FakeGstService(3);
        await new GstTableExporter(service).LoadAllAsync(GstTableKeys.Nil, new GstQuery());
        Assert.Equal("nil", service.Calls[0].Table);
    }

    [Fact]
    public async Task TableExporter_OverCapAsksAndTruncates()
    {
        var service = new FakeGstService(230);
        var asked = false;
        var loaded = await new GstTableExporter(service).LoadAllAsync(GstTableKeys.B2b, new GstQuery(), maxRows: 120,
            confirmOverCap: (total, max) => { asked = true; return total == 230 && max == 120; });
        Assert.True(asked);
        Assert.True(loaded.Truncated);
        Assert.Equal(120, loaded.Rows.Count);
    }

    // ── Offline-tool formats (H2) ──────────────────────────────────────

    [Theory]
    [InlineData("2026-11-05", "05-Nov-2026")]
    [InlineData("2026-03-31", "31-Mar-2026")]
    [InlineData("2026-11-05T10:20:00Z", "05-Nov-2026")]
    [InlineData("", "")]
    [InlineData("not a date", "not a date")]
    public void OfflineDate_UsesDdMmmYyyy(string input, string expected) =>
        Assert.Equal(expected, GstOfflineCsv.FormatDate(input));

    [Theory]
    [InlineData("27", "Maharashtra", "27-Maharashtra")]
    [InlineData("07", "Delhi", "07-Delhi")]
    [InlineData("27", "", "27")]
    [InlineData("27-Maharashtra", "Maharashtra", "27-Maharashtra")]
    [InlineData("", "", "")]
    public void OfflinePos_IsCodeDashName(string code, string name, string expected) =>
        Assert.Equal(expected, GstOfflineCsv.FormatPos(code, name));

    [Fact]
    public void OfflineNumbers_AreInvariantUnderAnyCulture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("1234.50", GstOfflineCsv.FormatMoney(1234.5m));
            Assert.Equal("2.5", GstOfflineCsv.FormatRate(2.5m));
            Assert.Equal("18", GstOfflineCsv.FormatRate(18.00m));
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void OfflineB2bCsv_HasFormattedDateAndPosAndNumericRate()
    {
        var row = new GstB2bRow
        {
            Ctin = "27ABCDE1234F1Z5", ReceiverName = "=Evil Co", InvoiceNo = "INV-1", InvoiceDate = "2026-11-05",
            InvoiceValue = 1180m, Pos = "27", PosName = "Maharashtra", Rate = 18m, TaxableValue = 1000m,
        };
        var text = Decode(GstOfflineCsv.Build(GstTableKeys.B2b, new object[] { row }));
        var line = text.Split("\r\n")[1];

        Assert.Equal("27ABCDE1234F1Z5,'=Evil Co,INV-1,05-Nov-2026,1180.00,27-Maharashtra,N,,Regular,,18,1000.00,0.00", line);
    }

    [Fact]
    public void OfflineNilCsv_WritesAllNilRows()
    {
        var rows = new object[]
        {
            new GstNilRow { Description = "Inter-State supplies to registered", NilAmount = 10m },
            new GstNilRow { Description = "Intra-State supplies to unregistered", ExemptAmount = 5m },
        };
        var lines = Decode(GstOfflineCsv.Build(GstTableKeys.Nil, rows)).TrimEnd().Split("\r\n");
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void OfflineCsv_UnknownTableIsEmpty() =>
        Assert.Empty(GstOfflineCsv.Build("exemp", new object[] { new GstNilRow() }));

    // ── Main window focus policy (M6) ──────────────────────────────────

    [Fact]
    public void FocusPolicy_DoesNotStealFocusFromAFocusedField()
    {
        var field = new object();
        Assert.False(WindowFocusPolicy.ShouldClaimFocusOnActivate(field, null));
        Assert.False(WindowFocusPolicy.ShouldClaimFocusOnActivate(null, field));
        Assert.True(WindowFocusPolicy.ShouldClaimFocusOnActivate(null, null));
    }

    private static string Decode(byte[] bytes)
    {
        var bom = Encoding.UTF8.GetPreamble().Length;
        return Encoding.UTF8.GetString(bytes, bom, bytes.Length - bom);
    }

    private sealed class FakeGstService : IGstReportService
    {
        private readonly int _total;
        public List<(string Table, int Page, int Limit)> Calls { get; } = new();

        public FakeGstService(int total) => _total = total;

        public Task<PaginatedApiResponse<T>?> GetTableAsync<T>(string table, GstQuery query, int page, int limit)
        {
            Calls.Add((table, page, limit));
            var from = (page - 1) * limit;
            var count = Math.Max(0, Math.Min(limit, _total - from));
            var data = Enumerable.Range(from, count).Select(i => (T)MakeRow(typeof(T), i)).ToList();
            return Task.FromResult<PaginatedApiResponse<T>?>(new PaginatedApiResponse<T>
            {
                Success = true,
                Data = data,
                Pagination = new PaginationMeta
                {
                    Page = page, Limit = limit, Total = _total,
                    TotalPages = (int)Math.Ceiling(_total / (double)limit), HasNext = from + count < _total,
                },
            });
        }

        private static object MakeRow(Type type, int i) =>
            type == typeof(GstB2bRow) ? new GstB2bRow { InvoiceNo = $"INV-{i}" } : Activator.CreateInstance(type)!;

        public Task<List<GstPeriodItem>> GetPeriodsAsync(string? fy = null) => throw new NotSupportedException();
        public Task<GstSummaryResponse?> GetSummaryAsync(GstQuery query) => throw new NotSupportedException();
        public Task<PaginatedApiResponse<HsnRow>?> GetHsnAsync(string kind, GstQuery query, int page, int limit) => throw new NotSupportedException();
        public Task<Gstr3bReport?> GetGstr3bAsync(GstQuery query) => throw new NotSupportedException();
        public Task<EwayCandidatesResponse?> GetEwayCandidatesAsync(GstQuery query, decimal? minValue, int page, int limit) => throw new NotSupportedException();
        public Task<GstWarningsResponse?> GetWarningsAsync(GstQuery query, string? severity, int page, int limit) => throw new NotSupportedException();
        public Task<(bool Success, string Message, string? Content, string? FileName)> DownloadGstr1JsonAsync(GstQuery query, bool force = false) => throw new NotSupportedException();
        public Task<(bool Success, string Message, string? Content, string? FileName)> DownloadEwayJsonAsync(GstQuery query, List<string> invoiceIds, EwayTransportDefaults defaults) => throw new NotSupportedException();
    }
}
