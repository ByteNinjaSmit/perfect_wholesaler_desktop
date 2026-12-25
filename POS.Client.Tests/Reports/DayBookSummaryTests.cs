using System.Text.Json;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Reports;

public class DayBookSummaryTests
{
    [Fact]
    public void ReadsNetSalesBranchCollectionsAdvancesAndTransfers()
    {
        const string json = """
            {"sales":{"netSales":900},"cashBank":{"transfers":150},
             "collections":{"franchiseCollections":858},"cashAdvances":{"given":200,"returned":50}}
            """;

        var summary = JsonSerializer.Deserialize<DayBookSummary>(json)!;

        Assert.Equal((900m, 150m, 858m, 200m, 50m),
            (summary.Sales.NetSales, summary.CashBank.Transfers, summary.Collections.FranchiseCollections,
             summary.CashAdvances.Given, summary.CashAdvances.Returned));
    }

    [Fact]
    public void AnOlderServerWithoutTheNewFields_ReadsAsZero()
    {
        var summary = JsonSerializer.Deserialize<DayBookSummary>("""{"sales":{"totalSales":100}}""")!;

        Assert.Equal((0m, 0m, 0m), (summary.Sales.NetSales, summary.CashAdvances.Given, summary.CashBank.Transfers));
    }
}
