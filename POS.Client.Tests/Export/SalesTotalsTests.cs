using POS.Client.Models;
using POS.Client.Services.Export;
using Xunit;

namespace POS.Client.Tests.Export;

/// <summary>NF-D4: cancelled/draft bills must not inflate list/export money totals.</summary>
public class SalesTotalsTests
{
    private static SaleInvoice Bill(string status, decimal total) => new() { Status = status, GrandTotal = total };

    [Theory]
    [InlineData("confirmed", true)]
    [InlineData("CONFIRMED", true)]
    [InlineData("cancelled", false)]
    [InlineData("draft", false)]
    public void CountsTowardTotals_ByStatus(string status, bool expected)
        => Assert.Equal(expected, Bill(status, 10).CountsTowardTotals);

    [Fact]
    public void ExportTotal_ExcludesCancelledAndDraft()
    {
        var cols = ExportColumnBuilder.For<SaleInvoice>()
            .Currency("Grand Total", r => SaleInvoice.CountedAmount(r, r.GrandTotal), ExportTotal.Sum)
            .Build();
        var rows = new object[] { Bill("confirmed", 100m), Bill("cancelled", 500m), Bill("draft", 70m), Bill("confirmed", 50m) };
        var totals = ExportTotals.Compute(cols, rows);
        Assert.Equal(150m, totals[0]);
    }
}
