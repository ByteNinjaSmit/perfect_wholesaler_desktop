using System.IO;
using ClosedXML.Excel;
using POS.Client.Helpers;
using POS.Client.Services.Export;
using Xunit;

namespace POS.Client.Tests.Export;

public class XlsxTableWriterTests
{
    private sealed record Sale(string BillNo, DateTime Date, decimal Total, decimal Margin);

    private static readonly IReadOnlyList<ExportColumn> Columns = ExportColumnBuilder.For<Sale>()
        .Text("Bill No", r => r.BillNo)
        .DateTime("Date", r => r.Date)
        .Currency("Total", r => r.Total, ExportTotal.Sum)
        .Percent("Margin", r => r.Margin)
        .Build();

    private static readonly ExportHeader Header =
        new("Perfect Wholesaler", "27ABCDE1234F1Z5", "Asha", new DateTime(2026, 11, 21, 15, 45, 0));

    private static ExportDocument Doc(IReadOnlyList<object> rows, IReadOnlyList<ExportSection>? sections = null) =>
        new("Sales Report", "Sales-Report", new[] { ("Period", "01-11-2026 to 21-11-2026") },
            new[] { new ExportSheet("Sales", Columns, rows, sections) });

    [Fact]
    public void WritesHeaderBlock_TypedCells_AndSubtotalRow()
    {
        var rows = new object[]
        {
            new Sale("A-1", new DateTime(2026, 11, 2, 10, 30, 0), 1234567.5m, 12.5m),
            new Sale("A-2", new DateTime(2026, 11, 3, 11, 0, 0), 100m, 0m),
        };

        using var wb = XlsxTableWriter.Build(Doc(rows), Header);
        var ws = wb.Worksheet(1);

        Assert.Equal("Perfect Wholesaler", ws.Cell(1, 1).GetString());
        Assert.Contains("27ABCDE1234F1Z5", ws.Cell(2, 1).GetString());
        Assert.Equal("Sales Report", ws.Cell(3, 1).GetString());
        Assert.Contains("Period", ws.Cell(4, 1).GetString());
        Assert.Contains("IST", ws.Cell(5, 1).GetString());

        var header = XlsxTableWriter.TableHeaderRow;
        Assert.Equal("Bill No", ws.Cell(header, 1).GetString());

        var total = ws.Cell(header + 1, 3);
        Assert.Equal(XLDataType.Number, total.DataType);
        Assert.Equal(1234567.5, total.GetDouble());
        Assert.Equal(XLDataType.DateTime, ws.Cell(header + 1, 2).DataType);
        Assert.Equal(0.125, ws.Cell(header + 1, 4).GetDouble(), 6);

        var totalsCell = ws.Cell(header + 3, 3);
        Assert.True(totalsCell.HasFormula);
        Assert.Contains("SUBTOTAL(109,C8:C9)", totalsCell.FormulaA1);
        Assert.Equal("Total", ws.Cell(header + 3, 1).GetString());
        Assert.True(ws.AutoFilter.IsEnabled);
    }

    [Fact]
    public void SavedFile_ReadsBackWithTheSameValues()
    {
        var path = Path.Combine(Path.GetTempPath(), $"export-test-{Guid.NewGuid():N}.xlsx");
        try
        {
            XlsxTableWriter.Save(Doc(new object[] { new Sale("A-1", DateTime.Today, 42m, 1m) }), Header, path);

            using var wb = new XLWorkbook(path);
            Assert.Equal(42, wb.Worksheet(1).Cell(XlsxTableWriter.TableHeaderRow + 1, 3).GetDouble());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ZeroRows_WritesHeaderAndNoRecords()
    {
        using var wb = XlsxTableWriter.Build(Doc(Array.Empty<object>()), Header);
        var ws = wb.Worksheet(1);

        Assert.Equal("Bill No", ws.Cell(XlsxTableWriter.TableHeaderRow, 1).GetString());
        Assert.Equal(XlsxTableWriter.NoRecordsText, ws.Cell(XlsxTableWriter.TableHeaderRow + 1, 1).GetString());
    }

    [Fact]
    public void Sections_GoOnASummarySheet()
    {
        var sections = new[] { new ExportSection("Sales", new[] { ("Total Sales", "₹1,000.00") }) };
        using var wb = XlsxTableWriter.Build(Doc(Array.Empty<object>(), sections), Header);

        var summary = wb.Worksheet(XlsxTableWriter.SummarySheetName);
        Assert.Equal("Sales", summary.Cell(XlsxTableWriter.TableHeaderRow, 1).GetString());
        Assert.Equal("Total Sales", summary.Cell(XlsxTableWriter.TableHeaderRow + 1, 1).GetString());
        Assert.Equal("₹1,000.00", summary.Cell(XlsxTableWriter.TableHeaderRow + 1, 2).GetString());
    }
}

public class PdfTablePaginatorTests
{
    private sealed record Item(int N, string Name, decimal Amount);

    private static ExportDocument Doc(int rows, int columns)
    {
        var b = ExportColumnBuilder.For<Item>().Text("Name", r => r.Name);
        for (var i = 1; i < columns; i++) b.Currency($"Amount {i}", r => r.Amount, ExportTotal.Sum);
        var data = Enumerable.Range(1, rows).Select(i => (object)new Item(i, $"Item {i}", i * 10m)).ToList();
        return new ExportDocument("Test Report", "Test", new[] { ("Store", "All Stores") },
            new[] { new ExportSheet("Test", b.Build(), data) });
    }

    private static readonly ExportHeader Header = new("Perfect Wholesaler", string.Empty, "Asha", new DateTime(2026, 11, 21, 15, 45, 0));

    [Fact]
    public void FewColumns_UsePortrait_ManyColumns_UseLandscape()
    {
        var portrait = new PdfTablePaginator(Doc(5, PdfTablePaginator.MaxPortraitColumns), Header);
        var landscape = new PdfTablePaginator(Doc(5, PdfTablePaginator.MaxPortraitColumns + 1), Header);

        Assert.True(portrait.PageSize.Height > portrait.PageSize.Width);
        Assert.True(landscape.PageSize.Width > landscape.PageSize.Height);
    }

    [Fact]
    public void ManyRows_SpanSeveralPages_AndEveryPageRenders()
    {
        var pag = new PdfTablePaginator(Doc(300, 4), Header);

        Assert.True(pag.PageCount > 2);
        for (var i = 0; i < pag.PageCount; i++)
        {
            using var page = pag.GetPage(i);
            Assert.NotNull(page.Visual);
        }
    }

    [Fact]
    public void EmptyDocument_StillHasOnePage()
    {
        var pag = new PdfTablePaginator(Doc(0, 3), Header);
        Assert.Equal(1, pag.PageCount);
    }

    [Fact]
    public void SavePdfTo_WritesAMultiPagePdf()
    {
        var path = Path.Combine(Path.GetTempPath(), $"export-test-{Guid.NewGuid():N}.pdf");
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var pag = new PdfTablePaginator(Doc(120, 4), Header);
                PrintOutput.SavePdfTo(new PrintJob { Title = "Test", FileStem = "Test", Paper = PrintPaper.A4, Paginator = pag }, path);
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        try
        {
            Assert.Null(failure);
            Assert.StartsWith("%PDF", File.ReadAllText(path, System.Text.Encoding.ASCII)[..8]);
        }
        finally { File.Delete(path); }
    }
}
