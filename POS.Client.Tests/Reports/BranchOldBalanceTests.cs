using System.Text.Json;
using POS.Client.Models;
using POS.Client.ViewModels.Reports;
using Xunit;

namespace POS.Client.Tests.Reports;

/// <summary>Branch old balance (dues from before this software): JSON shapes and the flags that drive the Branch Accounts screen.</summary>
public class BranchOldBalanceTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Accounts_report_reads_old_balance_on_branch_rows_and_totals()
    {
        const string json = """
        { "totals": { "bills": 1, "oldBalance": 500, "sales": 1000, "received": 200, "outstanding": 1300 },
          "branches": [ { "storeId": "s1", "storeName": "Pune", "bills": 1, "oldBalance": 500, "sales": 1000,
                          "received": 200, "outstanding": 1300, "byAccount": [] } ] }
        """;
        var report = JsonSerializer.Deserialize<FranchiseAccountsReport>(json, Web)!;

        Assert.Equal(500m, report.Totals.OldBalance);
        Assert.Equal(500m, Assert.Single(report.Branches).OldBalance);
    }

    [Fact]
    public void Accounts_report_without_old_balance_defaults_to_zero()
    {
        const string json = """
        { "totals": { "bills": 1, "sales": 1000, "received": 200, "outstanding": 800 },
          "branches": [ { "storeId": "s1", "storeName": "Pune", "bills": 1, "sales": 1000,
                          "received": 200, "outstanding": 800, "byAccount": [] } ] }
        """;
        var report = JsonSerializer.Deserialize<FranchiseAccountsReport>(json, Web)!;

        Assert.Equal(0m, report.Totals.OldBalance);
        Assert.Equal(0m, Assert.Single(report.Branches).OldBalance);
    }

    [Fact]
    public void Branch_with_nothing_outstanding_can_still_receive_while_analytics_row_cannot()
    {
        var branch = new FranchiseBranchAccount { StoreId = "s1", StoreName = "Pune", Outstanding = 0m };
        var analytics = new FranchiseAnalyticsRow { StoreId = "s1", StoreName = "Pune", Outstanding = 0m };

        Assert.True(branch.CanReceiveRow);
        Assert.False(analytics.CanReceiveRow);
    }

    [Fact]
    public void Analytics_row_can_receive_only_while_something_is_outstanding()
    {
        var analytics = new FranchiseAnalyticsRow { StoreId = "s1", StoreName = "Pune", Outstanding = 250m };

        Assert.True(analytics.CanReceiveRow);
    }

    [Fact]
    public void Opening_balance_reads_received_from_json_and_never_writes_it()
    {
        const string json = """{ "amount": 100, "asOf": "2026-12-01", "note": "Old dues", "received": 40 }""";
        var balance = JsonSerializer.Deserialize<FranchiseOpeningBalance>(json, Web)!;

        Assert.Equal(40m, balance.Received);
        Assert.Equal("Already received: ₹ 40.00", balance.ReceivedText);

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(balance, Web));
        Assert.True(doc.RootElement.TryGetProperty("amount", out _));
        Assert.False(doc.RootElement.TryGetProperty("received", out _));
        Assert.False(doc.RootElement.TryGetProperty("Received", out _));
    }

    [Fact]
    public void Opening_balance_received_text_is_empty_at_zero()
    {
        var balance = JsonSerializer.Deserialize<FranchiseOpeningBalance>("""{ "amount": 100, "received": 0 }""", Web)!;

        Assert.Equal(0m, balance.Received);
        Assert.Equal(string.Empty, balance.ReceivedText);
    }

    [Fact]
    public void Old_balance_statement_row_type_is_labelled_old_balance()
    {
        const string json = """{ "type": "old-balance", "particulars": "Old balance", "debit": 500, "balance": 500 }""";
        var row = JsonSerializer.Deserialize<FranchiseBranchStatementRow>(json, Web)!;

        Assert.Equal("Old Balance", row.TypeLabel);
        Assert.Equal("Old Balance", BranchStatementRowTypes.Label(BranchStatementRowTypes.OldBalance));
    }

    [Fact]
    public void Outstanding_old_balance_bill_keeps_its_bill_number_label()
    {
        const string json = """
        { "totals": { "bills": 0, "oldBalance": 500, "sales": 0, "received": 0, "outstanding": 500 },
          "outstandingBills": [ { "id": "old-balance", "billNo": "Old Balance", "refNo": "",
                                  "billDate": "2026-11-30T18:30:00Z", "total": 500, "paid": 0, "due": 500 } ],
          "payments": [] }
        """;
        var detail = JsonSerializer.Deserialize<FranchiseBranchAccountDetail>(json, Web)!;

        var bill = Assert.Single(detail.OutstandingBills);
        Assert.Equal("Old Balance", bill.BillNo);
        Assert.Equal(500m, bill.Due);
        Assert.Equal(500m, detail.Totals.OldBalance);
    }

    [Fact]
    public void Header_cards_follow_the_branch_accounts_totals_on_that_tab_only()
    {
        var vm = new FranchiseReportViewModel(null!, null!, null!, null!, null!, null!, null!)
        {
            Summary = new SalesReportSummary { TotalBills = 1, TotalPaid = 200m, TotalUnpaid = 800m },
        };
        vm.Accounts.Apply(
            new FranchiseAccountTotals { Bills = 1, OldBalance = 500m, Sales = 1000m, Received = 450m, Outstanding = 1050m, CashReceived = 450m },
            new List<FranchiseBranchAccount>());

        Assert.Equal(200m, vm.HeaderSummary.TotalPaid);
        Assert.True(vm.ShowOldBalanceNote);

        vm.ShowBranchAccounts = true;

        Assert.Equal(450m, vm.HeaderSummary.TotalPaid);
        Assert.Equal(1050m, vm.HeaderSummary.TotalUnpaid);
        Assert.False(vm.ShowOldBalanceNote);
    }
}
