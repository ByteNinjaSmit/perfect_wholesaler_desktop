using System.Text.Json;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.Reports;

public class PaymentHistoryAndBranchTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static FranchisePaymentLeg Leg(string method, decimal amount, DateTime date) =>
        new() { Method = method, AccountType = method, Amount = amount, Date = date };

    [Fact]
    public void Two_tenders_are_summarised_as_hybrid_and_status_follows_the_server()
    {
        var legs = new[]
        {
            Leg("upi", 300m, new DateTime(2026, 12, 2)),
            Leg("cash", 500m, new DateTime(2026, 12, 1)),
        };
        var summary = PaymentHistorySummary.Build(1000m, 800m, "partial", legs);

        Assert.Equal("Hybrid: Cash 500.00 + UPI 300.00 + Credit 200.00", summary.TenderSummary);
        Assert.Equal(200m, summary.Due);
        Assert.Equal("Partial", summary.Status);
        Assert.Equal("Cash", summary.Legs[0].MethodLabel);   // oldest first
    }

    [Fact]
    public void Single_tender_and_fully_paid_has_no_hybrid_prefix()
    {
        var summary = PaymentHistorySummary.Build(800m, 800m, "paid", new[] { Leg("cash", 800m, DateTime.Now) });
        Assert.Equal("Cash 800.00", summary.TenderSummary);
        Assert.Equal("Paid", summary.Status);
        Assert.Equal(0m, summary.Due);
        Assert.True(summary.HasLegs);
    }

    [Fact]
    public void Credit_bill_without_payments_shows_credit_and_unpaid()
    {
        var summary = PaymentHistorySummary.Build(500m, 0m, null, null);
        Assert.Equal("Credit 500.00", summary.TenderSummary);
        Assert.Equal("Unpaid", summary.Status);
        Assert.True(summary.HasNoLegs);
    }

    [Fact]
    public void Leg_parses_received_by_and_note_and_labels_bank_and_upi()
    {
        const string json = """
        [ { "date": "2026-12-01T10:00:00Z", "method": "upi", "accountId": "a1", "accountName": "Shop UPI", "accountType": "upi",
            "amount": 100, "kind": "settlement", "receivedBy": "Asha", "note": "Franchise credit settlement" },
          { "date": "2026-12-01T10:00:00Z", "method": "bank", "accountName": "HDFC", "accountType": "bank", "amount": 50, "kind": "at-bill" } ]
        """;
        var legs = JsonSerializer.Deserialize<List<FranchisePaymentLeg>>(json, Web)!;
        Assert.Equal("Asha", legs[0].ReceivedBy);
        Assert.Equal("Franchise credit settlement", legs[0].Note);
        Assert.Equal("UPI", legs[0].MethodLabel);
        Assert.Equal("Bank", legs[1].MethodLabel);
        Assert.Equal(string.Empty, legs[1].ReceivedBy);
    }

    [Fact]
    public void Sale_detail_exposes_payment_history_from_paid_total_and_legs()
    {
        const string json = """
        { "_id": "b1", "paymentStatus": "partial", "paidAmount": 300, "summary": { "grandTotal": 1000 },
          "paymentLegs": [ { "date": "2026-12-01T10:00:00Z", "method": "cash", "accountType": "cash", "amount": 300, "kind": "at-bill" } ] }
        """;
        var history = JsonSerializer.Deserialize<SaleDetail>(json, Web)!.PaymentHistory;
        Assert.Equal(1000m, history.Total);
        Assert.Equal(700m, history.Due);
        Assert.Equal("Hybrid: Cash 300.00 + Credit 700.00", history.TenderSummary);
    }

    [Fact]
    public void Branch_account_detail_parses_bills_and_history()
    {
        const string json = """
        { "store": { "id": "s1", "name": "Alpha" },
          "totals": { "bills": 3, "sales": 3000, "received": 1200, "outstanding": 1800 },
          "outstandingBills": [ { "id": "b1", "billNo": 7, "billDate": "2026-12-01T10:00:00Z", "total": 1000, "paid": 400, "due": 600 } ],
          "payments": [ { "billId": "b1", "billNo": 7, "date": "2026-12-03T10:00:00Z", "method": "cash", "accountName": "Cash in Hand",
                          "accountType": "cash", "amount": 400, "kind": "settlement", "receivedBy": "Asha" } ] }
        """;
        var detail = JsonSerializer.Deserialize<FranchiseBranchAccountDetail>(json, Web)!;
        Assert.Equal("Alpha", detail.Store.Name);
        Assert.Equal(1800m, detail.Totals.Outstanding);
        Assert.Equal("7", detail.OutstandingBills[0].BillNo);
        Assert.Equal(600m, detail.OutstandingBills[0].Due);
        Assert.Equal("7", detail.Payments[0].BillNo);
        Assert.Equal("Asha", detail.Payments[0].ReceivedBy);
        Assert.Equal("Settlement", detail.Payments[0].KindLabel);
    }

    [Theory]
    [InlineData("invoice", "confirmed", 1000, 400, true)]
    [InlineData("invoice", "confirmed", 1000, 1000, false)]   // nothing due
    [InlineData("invoice", "cancelled", 1000, 0, false)]      // cancelled
    [InlineData("estimate", "confirmed", 1000, 0, false)]     // estimates carry no receivable
    public void Receive_is_offered_only_on_a_due_confirmed_invoice(string type, string status, double total, double paid, bool expected)
    {
        var row = new FranchiseSaleListItem { BillType = type, Status = status, GrandTotal = (decimal)total, Paid = (decimal)paid };
        Assert.Equal(expected, row.IsReceivable);
    }
}
