using System.IO;
using ClosedXML.Excel;
using POS.Client.Models;
using POS.Client.Services.Import;
using Xunit;

namespace POS.Client.Tests.Import;

public class PurchaseExcelImportServiceTests
{
    private static MemoryStream Workbook(Action<IXLWorksheet> fill)
    {
        using var wb = new XLWorkbook();
        fill(wb.Worksheets.Add("Sheet1"));
        var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static PurchaseExcelImportService Service() => new(null!);

    [Fact]
    public void ParsesValidRows_WithAliasHeaders_AndOptionalColumns()
    {
        using var ms = Workbook(ws =>
        {
            ws.Cell(1, 1).Value = "Product Code"; ws.Cell(1, 2).Value = "qty"; ws.Cell(1, 3).Value = "Purchase Rate";
            ws.Cell(1, 4).Value = "GST%"; ws.Cell(1, 5).Value = "MRP";
            ws.Cell(2, 1).Value = 8901234567890d; ws.Cell(2, 2).Value = 5; ws.Cell(2, 3).Value = 10.5; ws.Cell(2, 4).Value = 12;
        });

        var result = new PurchaseImportResult();
        var rows = Service().Parse(ms, result);

        var row = Assert.Single(rows);
        Assert.Equal("8901234567890", row.Barcode);
        Assert.Equal(5m, row.Quantity);
        Assert.Equal(10.5m, row.PurchaseRate);
        Assert.Equal(12m, row.GstPercent);
        Assert.Null(row.Mrp);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void FlagsInvalidRows_WithExcelRowNumbers()
    {
        using var ms = Workbook(ws =>
        {
            ws.Cell(1, 1).Value = "Barcode"; ws.Cell(1, 2).Value = "Quantity"; ws.Cell(1, 3).Value = "PurchaseRate";
            ws.Cell(2, 1).Value = "A1"; ws.Cell(2, 2).Value = 0;  ws.Cell(2, 3).Value = 5;     // qty 0
            ws.Cell(3, 1).Value = "A2"; ws.Cell(3, 2).Value = 2;  ws.Cell(3, 3).Value = -1;    // negative rate
            ws.Cell(4, 1).Value = "A3"; ws.Cell(4, 2).Value = "x"; ws.Cell(4, 3).Value = 5;    // not a number
            ws.Cell(5, 1).Value = "A4"; ws.Cell(5, 2).Value = 3;  ws.Cell(5, 3).Value = 0;     // valid (free item)
        });

        var result = new PurchaseImportResult();
        var rows = Service().Parse(ms, result);

        Assert.Single(rows);
        Assert.Equal(3, result.TotalRows - rows.Count);
        Assert.Equal(new[] { 2, 3, 4 }, result.Issues.Select(i => i.RowNumber).ToArray());
    }

    [Fact]
    public void MissingRequiredColumn_Throws()
    {
        using var ms = Workbook(ws =>
        {
            ws.Cell(1, 1).Value = "Barcode"; ws.Cell(1, 2).Value = "Quantity";
            ws.Cell(2, 1).Value = "A1"; ws.Cell(2, 2).Value = 1;
        });

        var ex = Assert.Throws<InvalidDataException>(() => Service().Parse(ms, new PurchaseImportResult()));
        Assert.Contains("PurchaseRate", ex.Message);
    }

    [Fact]
    public void TemplateRoundTrips_AsAValidWorkbook()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pw-import-template-{Guid.NewGuid():N}.xlsx");
        try
        {
            var svc = Service();
            svc.WriteTemplate(path);

            var result = new PurchaseImportResult();
            using var stream = File.OpenRead(path);
            var rows = svc.Parse(stream, result);

            Assert.Single(rows);          // the example row
            Assert.Empty(result.Issues);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
