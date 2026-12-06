using POS.Client.Helpers;
using POS.Client.Models;
using Xunit;

namespace POS.Client.Tests.BillDetail;

public class SalePaymentHistoryTests
{
    private static readonly DateTime Day1 = new(2026, 12, 6, 20, 0, 0);
    private static readonly DateTime Day2 = new(2026, 12, 7, 11, 0, 0);

    private static SaleDetail Bill(decimal total, decimal paid, params SalePaymentSplit[] legs) => new()
    {
        BillType = "invoice",
        Status = "confirmed",
        BillDate = Day1,
        PaidAmount = paid,
        Summary = new SaleSummaryNested { GrandTotal = total, FinalAmount = total },
        PaymentSplits = legs.ToList(),
    };

    [Fact]
    public void CreditBill_ShowsCashAtBilling_CreditLeft_AndLaterReceipt()
    {
        var d = Bill(450, 450,
            new SalePaymentSplit { Method = "cash", Amount = 200, Status = "completed", Kind = "bill" },
            new SalePaymentSplit { Method = "credit", Amount = 250, Status = "completed", Kind = "bill" },
            new SalePaymentSplit { Method = "cash", Amount = 250, Status = "completed", Kind = "settlement", PaidAt = Day2 });

        var h = SalePaymentHistory.Build(d);

        Assert.Equal(3, h.Count);
        Assert.Equal(("Cash at billing", 200m, false), (h[0].Label, h[0].Amount, h[0].IsReceipt));
        Assert.Equal(("Left on credit", 250m, true), (h[1].Label, h[1].Amount, h[1].IsCredit));
        Assert.Equal(("Cash received", 250m, true), (h[2].Label, h[2].Amount, h[2].IsReceipt));
        Assert.Equal(Day2, h[2].Date);
        Assert.Equal(0m, d.AmountDue);
    }

    [Fact]
    public void FullyPaidCashBill_HasNoHistory()
    {
        var d = Bill(450, 450, new SalePaymentSplit { Method = "cash", Amount = 450, Status = "completed" });
        Assert.False(SalePaymentHistory.ShouldShow(d));
        Assert.Empty(SalePaymentHistory.Build(d));
    }

    [Fact]
    public void CreditOnlyBillWithNoLegs_ShowsWholeAmountLeftOnCredit()
    {
        var d = Bill(450, 0);
        var h = SalePaymentHistory.Build(d);
        Assert.Single(h);
        Assert.Equal(("Left on credit", 450m), (h[0].Label, h[0].Amount));
    }

    [Fact]
    public void EstimateAndCancelledBills_AreSkipped()
    {
        var est = Bill(450, 0); est.BillType = "estimate";
        var can = Bill(450, 0); can.Status = "cancelled";
        Assert.Empty(SalePaymentHistory.Build(est));
        Assert.Empty(SalePaymentHistory.Build(can));
    }
}
