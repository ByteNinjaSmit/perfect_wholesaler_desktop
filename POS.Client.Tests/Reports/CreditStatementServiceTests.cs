using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

public class CreditStatementServiceTests
{
    [Fact]
    public void QueryStrings_CarryTheFiltersAndSkipEmptyOnes()
    {
        Assert.Equal(
            "reports/credit-statement?scope=company&kind=all&direction=all&status=open&search=ram%20%26%20co&sort=outstanding&page=2&limit=25",
            CreditStatementService.BuildListUrl(new CreditStatementQuery { Scope = "company", Search = " ram & co ", Page = 2, Limit = 25 }));
        Assert.Equal(
            "reports/credit-statement?kind=all&direction=all&status=open&sort=outstanding&age=over30&minAmount=10000&maxAmount=20000.5&idleDays=30&page=1&limit=50",
            CreditStatementService.BuildListUrl(new CreditStatementQuery { Age = "over30", MinAmount = 10000m, MaxAmount = 20000.50m, IdleDays = 30 }));
        Assert.Equal("reports/credit-statement/stats?scope=store&storeId=s1", CreditStatementService.BuildStatsUrl(new CreditStatsQuery("store", "s1")));
        Assert.Contains("&method=upi&", CreditStatementService.BuildHistoryUrl(new CreditHistoryQuery { Method = "upi" }));
        Assert.Equal(
            "reports/credit-statement/accounts/customer/s1~m~98?storeId=s1&direction=receivable",
            CreditStatementService.BuildAccountUrl(new CreditAccountQuery("customer", "s1~m~98", "receivable", StoreId: "s1")));
        Assert.Equal(
            "reports/credit-statement/history?flow=out&accountId=a1&dateFrom=2026-12-01&dateTo=2026-12-29&page=1&limit=50",
            CreditStatementService.BuildHistoryUrl(new CreditHistoryQuery
            {
                Flow = "out", AccountId = "a1", DateFrom = new DateTime(2026, 12, 1), DateTo = new DateTime(2026, 12, 29),
            }));
        Assert.Equal("reports/credit-statement/customers/warehouse~c~1/receive", CreditStatementService.ReceivePath("warehouse~c~1"));
    }

    [Fact]
    public async Task ReceiveBody_HasNoNullsAndNoEmptyNote()
    {
        var request = new SettleSaleRequest { Legs = new() { new SettleLeg { Amount = 10m, Method = "cash" } } };

        Assert.Equal("{\"legs\":[{\"amount\":10,\"method\":\"cash\"}]}", await CreditStatementService.ReceiveBody(request).ReadAsStringAsync());
        request.Note = " part ";
        Assert.EndsWith("\"note\":\"part\"}", await CreditStatementService.ReceiveBody(request).ReadAsStringAsync());
    }

    private static T Read<T>(string json) => JsonSerializer.Deserialize<ApiResponse<T>>(json)!.Data!;

    private const string RowJson =
        "{\"key\":\"central~s~1\",\"kind\":\"customer\",\"direction\":\"receivable\",\"accountId\":\"central~s~1\",\"partyId\":null,"
        + "\"name\":\"Ram\",\"mobile\":null,\"code\":null,\"note\":\"Credit bills\",\"storeId\":null,\"storeName\":null,"
        + "\"total\":null,\"settled\":null,\"outstanding\":1250.5,\"openItems\":2,\"oldestDate\":\"2026-11-01T05:00:00.000Z\","
        + "\"ageDays\":58,\"lastPaymentDate\":null,\"canSettle\":true,\"viewOnly\":false}";

    [Fact]
    public void Deserializes_TheList()
    {
        var result = Read<CreditStatementResult>(
            "{\"success\":true,\"message\":\"ok\",\"data\":{\"rows\":[" + RowJson + "],\"summary\":{\"toReceive\":1250.5,\"toPay\":0,\"net\":1250.5,"
            + "\"receivableAccounts\":1,\"payableAccounts\":0,\"byKind\":[{\"kind\":\"customer\",\"receivable\":1250.5,\"payable\":0,\"accounts\":1}],"
            + "\"ageing\":{\"receivable\":{\"d30\":0,\"d60\":1250.5,\"d90\":0,\"over90\":0},\"payable\":{\"d30\":0,\"d60\":0,\"d90\":0,\"over90\":0}}},"
            + "\"kinds\":[\"customer\"],\"page\":1,\"limit\":50,\"total\":1,\"totalPages\":1}}");

        var row = Assert.Single(result.Rows);
        Assert.Equal((1250.5m, "-", "-", "Central", "58 days"), (row.Outstanding, row.TotalText, row.LastPaymentText, row.StoreText, row.AgeText));
        Assert.Equal(1250.5m, result.Summary.Ageing.Receivable.D60);
        Assert.Equal("customer", Assert.Single(result.Kinds));
    }

    [Fact]
    public void Deserializes_TheAccount()
    {
        var detail = Read<CreditAccountDetail>(
            "{\"success\":true,\"data\":{\"account\":" + RowJson + ",\"items\":[{\"id\":\"i1\",\"type\":\"credit_bill\",\"refNo\":124,"
            + "\"date\":\"2026-11-01T05:00:00.000Z\",\"total\":2000,\"paid\":749.5,\"due\":1250.5,\"ageDays\":58,\"status\":\"partial\"}],"
            + "\"payments\":[{\"id\":\"p1\",\"date\":\"2026-11-05T05:00:00.000Z\",\"kind\":\"customer\",\"flow\":\"in\",\"name\":\"Ram\","
            + "\"refNo\":\"124\",\"description\":\"Settlement\",\"method\":\"upi\",\"accountId\":null,\"accountName\":null,\"accountType\":null,"
            + "\"amount\":749.5,\"receivedBy\":null}]}}");

        var item = Assert.Single(detail.Items);
        Assert.Equal(("124", "Credit bill", "Partial", "1,250.50"), (item.RefNo, item.TypeText, item.StatusText, item.DueText));
        var payment = Assert.Single(detail.Payments);
        Assert.Equal(("UPI", "-"), (payment.MethodText, payment.AccountText));
    }

    [Fact]
    public void Deserializes_Stats()
    {
        var stats = Read<CreditStats>(
            "{\"success\":true,\"data\":{\"toReceive\":10,\"toPay\":4,\"net\":6,\"receivableAccounts\":1,\"payableAccounts\":1,"
            + "\"overdueReceivable\":3,\"overduePayable\":0,\"oldestReceivableDays\":41,\"oldestPayableDays\":null,"
            + "\"collected\":{\"today\":1,\"thisMonth\":2,\"lastMonth\":3},\"paidOut\":{\"today\":4,\"thisMonth\":5,\"lastMonth\":6},"
            + "\"byKind\":[{\"kind\":\"staff\",\"receivable\":0,\"payable\":4,\"accounts\":1}],"
            + "\"ageing\":{\"receivable\":{\"d30\":7,\"d60\":3,\"d90\":0,\"over90\":0},\"payable\":{\"d30\":4,\"d60\":0,\"d90\":0,\"over90\":0}},"
            + "\"topReceivable\":[{\"key\":\"k\",\"kind\":\"customer\",\"name\":\"Ram\",\"storeName\":null,\"outstanding\":10,\"ageDays\":41}],"
            + "\"topPayable\":[],\"monthly\":[{\"month\":\"2026-12\",\"moneyIn\":2,\"moneyOut\":5}]}}");

        Assert.Equal((10m, 3m, 41, (int?)null), (stats.ToReceive, stats.OverdueReceivable, stats.OldestReceivableDays!.Value, stats.OldestPayableDays));
        Assert.Equal((2m, 6m), (stats.Collected.ThisMonth, stats.PaidOut.LastMonth));
        Assert.Equal("Ram", Assert.Single(stats.TopReceivable).Name);
        Assert.Equal(5m, Assert.Single(stats.Monthly).MoneyOut);
    }

    [Fact]
    public void Deserializes_HistoryAndReceipt()
    {
        var history = Read<CreditHistoryResult>(
            "{\"success\":true,\"data\":{\"rows\":[{\"id\":\"p1\",\"date\":\"2026-12-05T05:00:00.000Z\",\"kind\":\"supplier\",\"flow\":\"out\","
            + "\"amount\":500,\"accountName\":\"HDFC\"}],\"summary\":{\"moneyIn\":0,\"moneyOut\":500,\"net\":-500,\"entries\":1,"
            + "\"byAccount\":[{\"accountId\":\"a1\",\"accountName\":\"HDFC\",\"accountType\":\"bank\",\"moneyIn\":0,\"moneyOut\":500}]},"
            + "\"page\":1,\"limit\":50,\"total\":1,\"totalPages\":1}}");
        Assert.True(Assert.Single(history.Rows).IsOut);
        Assert.Equal((500m, -500m, "HDFC"), (history.Summary.MoneyOut, history.Summary.Net, history.Summary.ByAccount[0].AccountName));

        var receipt = Read<CreditReceiveResult>(
            "{\"success\":true,\"data\":{\"received\":100,\"outstandingBefore\":1250.5,\"outstandingAfter\":1150.5,"
            + "\"bills\":[{\"id\":\"i1\",\"billNo\":124,\"applied\":100,\"dueAfter\":1150.5}]}}");
        Assert.Equal((100m, 1150.5m), (receipt.Received, receipt.OutstandingAfter));
    }
}
