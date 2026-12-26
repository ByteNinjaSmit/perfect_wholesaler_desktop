using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Billing;

public class PaymentTenderRebalancerTests
{
    private const decimal Total = 450m;
    private static readonly TenderPrefill AllCash = new(450m, 0m, 0m);
    private static readonly TenderPrefill AllUpi = new(0m, 450m, 0m);
    private static readonly TenderPrefill AllCredit = new(0m, 0m, 450m);

    private static TenderPrefill Edit(TenderPrefill start, PaymentTender edited, decimal typed,
        bool creditTakesRemainder = false, PaymentTender main = PaymentTender.Cash)
        => PaymentTenderRebalancer.Rebalance(Total, start, edited, typed, creditTakesRemainder, main);

    [Fact]
    public void Cash_reduced_moves_the_rest_to_upi_not_credit()
        => Assert.Equal(new TenderPrefill(400m, 50m, 0m), Edit(AllCash, PaymentTender.Cash, 400m));

    [Fact]
    public void Upi_reduced_moves_the_rest_to_cash_not_credit()
        => Assert.Equal(new TenderPrefill(50m, 400m, 0m), Edit(AllUpi, PaymentTender.Bank, 400m, main: PaymentTender.Bank));

    [Fact]
    public void Typed_credit_is_kept_while_cash_and_upi_are_resplit()
    {
        var withCredit = Edit(AllCash, PaymentTender.Credit, 50m);
        Assert.Equal(new TenderPrefill(400m, 0m, 50m), withCredit);
        Assert.Equal(new TenderPrefill(300m, 100m, 50m), Edit(withCredit, PaymentTender.Cash, 300m));
        Assert.Equal(new TenderPrefill(280m, 120m, 50m), Edit(withCredit, PaymentTender.Bank, 120m));
    }

    [Fact]
    public void Credit_shrinks_only_when_the_paid_amount_leaves_no_room()
        => Assert.Equal(new TenderPrefill(430m, 0m, 20m), Edit(new(400m, 0m, 50m), PaymentTender.Cash, 430m));

    [Fact]
    public void Credit_edit_uses_the_tender_the_bill_is_paid_in()
    {
        Assert.Equal(new TenderPrefill(0m, 400m, 50m), Edit(AllUpi, PaymentTender.Credit, 50m, main: PaymentTender.Bank));
        Assert.Equal(new TenderPrefill(0m, 400m, 50m), Edit(AllUpi, PaymentTender.Credit, 50m, main: PaymentTender.Cash));
        Assert.Equal(new TenderPrefill(350m, 50m, 50m), Edit(new(400m, 50m, 0m), PaymentTender.Credit, 50m));
        Assert.Equal(new TenderPrefill(0m, 30m, 420m), Edit(new(400m, 50m, 0m), PaymentTender.Credit, 420m));
    }

    [Fact]
    public void Credit_cleared_goes_back_to_the_paid_tenders()
        => Assert.Equal(AllCash, Edit(new(400m, 0m, 50m), PaymentTender.Credit, 0m));

    [Fact]
    public void Credit_bill_keeps_the_unpaid_rest_on_credit()
    {
        var part = Edit(AllCredit, PaymentTender.Cash, 100m, creditTakesRemainder: true);
        Assert.Equal(new TenderPrefill(100m, 0m, 350m), part);
        Assert.Equal(new TenderPrefill(100m, 50m, 300m), Edit(part, PaymentTender.Bank, 50m, creditTakesRemainder: true));
    }

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(9999, 450)]
    public void Typed_amount_is_clamped_to_the_bill(double typed, double expected)
        => Assert.Equal((decimal)expected, Edit(AllCash, PaymentTender.Cash, (decimal)typed).Cash);

    [Fact]
    public void Tenders_always_add_up_to_the_bill()
    {
        foreach (var start in new[] { AllCash, AllUpi, AllCredit, new TenderPrefill(200m, 150m, 100m) })
        foreach (var edited in Enum.GetValues<PaymentTender>())
        foreach (var main in new[] { PaymentTender.Cash, PaymentTender.Bank })
        foreach (var remainder in new[] { true, false })
        foreach (var typed in new[] { 0m, 33.33m, 200m, 450m, 700m })
        {
            var r = Edit(start, edited, typed, remainder, main);
            Assert.Equal(Total, r.Cash + r.Bank + r.Credit);
            Assert.True(r.Cash >= 0m && r.Bank >= 0m && r.Credit >= 0m);
            if (edited != PaymentTender.Credit && !remainder) Assert.True(r.Credit <= start.Credit);
        }
    }
}
