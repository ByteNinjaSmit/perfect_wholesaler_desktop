using System.Text.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Reports;

public class FranchiseAccountsTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(1000, 400, "confirmed", 600)]
    [InlineData(1000, 1000, "confirmed", 0)]
    [InlineData(1000, 1200, "confirmed", 0)]      // over-paid never goes negative
    [InlineData(1000, 0, "cancelled", 0)]         // nothing is owed on a cancelled bill
    [InlineData(1000.555, 0.005, "confirmed", 1000.55)]
    public void Due_is_never_negative_and_zero_when_cancelled(double total, double paid, string status, double expected)
    {
        Assert.Equal((decimal)expected, FranchiseAccountMath.Due((decimal)total, (decimal)paid, status));
    }

    [Theory]
    [InlineData(250, 1000, 25.0)]
    [InlineData(333.33, 1000, 33.3)]
    [InlineData(100, 0, 0)]
    public void Percent_of_received(double amount, double total, double expected)
    {
        Assert.Equal((decimal)expected, FranchiseAccountMath.Percent((decimal)amount, (decimal)total));
    }

    [Fact]
    public void List_item_parses_paid_and_status_and_computes_due()
    {
        const string json = """
        { "_id": "b1", "billNo": 12, "status": "confirmed", "paidAmount": 300, "paymentStatus": "partial",
          "billDate": "2026-12-01T10:00:00Z", "summary": { "grandTotal": 1000 } }
        """;
        var item = JsonSerializer.Deserialize<FranchiseSaleListItem>(json, Web)!;
        Assert.Equal(300m, item.Paid);
        Assert.Equal("partial", item.PaymentStatus);
        Assert.Equal(700m, item.Due);
        Assert.True(item.HasDue);
    }

    [Fact]
    public void Accounts_report_deserialises_with_shares_and_type_totals()
    {
        const string json = """
        { "success": true, "message": "ok", "data": {
          "totals": { "bills": 5, "sales": 5000, "received": 3000, "outstanding": 2000,
                      "cashReceived": 1000, "bankReceived": 1500, "upiReceived": 500 },
          "branches": [ {
            "storeId": "s1", "storeName": "Pune", "bills": 5, "sales": 5000, "received": 3000, "outstanding": 2000,
            "lastBillDate": "2026-12-02T08:00:00Z", "lastPaymentDate": null,
            "byAccount": [
              { "accountId": "a1", "accountName": "HDFC", "accountType": "bank", "method": "bank", "amount": 1500, "payments": 2 },
              { "accountId": null, "accountName": "Cash (default)", "accountType": "cash", "method": "cash", "amount": 1000, "payments": 3 },
              { "accountId": "a3", "accountName": "GPay", "accountType": "upi", "method": "upi", "amount": 500, "payments": 1 } ] } ] } }
        """;
        var resp = JsonSerializer.Deserialize<ApiResponse<FranchiseAccountsReport>>(json, Web)!;
        var report = resp.Data!;

        Assert.Equal(1000m, report.Totals.CashReceived);
        var branch = Assert.Single(report.Branches);
        Assert.Equal("Pune", branch.StoreName);
        Assert.True(branch.HasOutstanding);
        Assert.NotNull(branch.LastBillDate);
        Assert.Null(branch.LastPaymentDate);
        Assert.Equal(3, branch.ByAccount.Count);
        Assert.Equal(50.0m, branch.ByAccount[0].PercentOfReceived);
        Assert.True(string.IsNullOrEmpty(branch.ByAccount[1].AccountId));
        Assert.Equal(1500m, branch.BankReceived);
        Assert.Equal(1000m, branch.CashReceived);
        Assert.Equal(500m, branch.UpiReceived);
        Assert.Equal("UPI", branch.ByAccount[2].AccountTypeLabel);
    }

    [Fact]
    public void Sale_detail_parses_payment_legs_and_defaults_to_empty()
    {
        const string withLegs = """
        { "_id": "b1", "paymentLegs": [
          { "date": "2026-12-01T10:00:00Z", "method": "cash", "accountId": "a1", "accountName": "Cash", "accountType": "cash", "amount": 200, "kind": "at-bill" },
          { "date": "2026-12-05T10:00:00Z", "method": "upi", "accountId": null, "accountName": "UPI (default)", "accountType": "upi", "amount": 100, "kind": "settlement" } ] }
        """;
        var detail = JsonSerializer.Deserialize<SaleDetail>(withLegs, Web)!;
        Assert.Equal(2, detail.PaymentLegs.Count);
        Assert.Equal("Paid at billing", detail.PaymentLegs[0].KindLabel);
        Assert.Equal("Settlement", detail.PaymentLegs[1].KindLabel);
        Assert.Equal(300m, detail.PaymentLegs.Sum(l => l.Amount));

        var without = JsonSerializer.Deserialize<SaleDetail>("""{ "_id": "b2" }""", Web)!;
        Assert.Empty(without.PaymentLegs);
    }
}
