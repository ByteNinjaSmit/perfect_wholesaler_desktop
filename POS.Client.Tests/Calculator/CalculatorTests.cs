using POS.Client.Services.Calculator;
using POS.Client.ViewModels;
using Xunit;

namespace POS.Client.Tests.Calculator;

public class CalculatorMathTests
{
    [Fact]
    public void Gst_Exclusive_AddsTaxOnTop()
    {
        Assert.True(CalculatorMath.TryComputeGst(1000m, 18m, false, out var b, out _));
        Assert.Equal(1000m, b.Taxable);
        Assert.Equal(180m, b.GstAmount);
        Assert.Equal(90m, b.Cgst);
        Assert.Equal(90m, b.Sgst);
        Assert.Equal(180m, b.Igst);
        Assert.Equal(1180m, b.Total);
    }

    [Fact]
    public void Gst_Inclusive_ExtractsTaxable()
    {
        Assert.True(CalculatorMath.TryComputeGst(1180m, 18m, true, out var b, out _));
        Assert.Equal(1000m, b.Taxable);
        Assert.Equal(180m, b.GstAmount);
        Assert.Equal(1180m, b.Total);
    }

    [Fact]
    public void Gst_OddPaise_CgstPlusSgstEqualsGst()
    {
        Assert.True(CalculatorMath.TryComputeGst(100.05m, 5m, false, out var b, out _));
        Assert.Equal(b.GstAmount, b.Cgst + b.Sgst);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Gst_RateOutOfRange_Fails(int rate)
    {
        Assert.False(CalculatorMath.TryComputeGst(100m, rate, false, out _, out var error));
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Margin_FromSelling_ComputesProfitMarginMarkup()
    {
        var m = CalculatorMath.MarginFromSellingPrice(80m, 100m);
        Assert.Equal(20m, m.Profit);
        Assert.Equal(20m, m.MarginPercent);
        Assert.Equal(25m, m.MarkupPercent);
    }

    [Fact]
    public void Margin_ZeroDivisors_AreNull()
    {
        Assert.Null(CalculatorMath.MarginFromSellingPrice(10m, 0m).MarginPercent);
        Assert.Null(CalculatorMath.MarginFromSellingPrice(0m, 10m).MarkupPercent);
    }

    [Fact]
    public void Margin_FromMarginPercent_DerivesSelling()
    {
        Assert.True(CalculatorMath.TryMarginFromMarginPercent(80m, 20m, out var m, out _));
        Assert.Equal(100m, m.SellingPrice);
        Assert.Equal(25m, m.MarkupPercent);
        Assert.False(CalculatorMath.TryMarginFromMarginPercent(80m, 100m, out _, out _));
    }
}

public class CalculatorEngineTests
{
    private static CalculatorEngine Type(string keys)
    {
        var e = new CalculatorEngine();
        foreach (var c in keys) e.PressChar(c);
        return e;
    }

    [Theory]
    [InlineData("2+3=", "5")]
    [InlineData("2+3*4=", "20")]
    [InlineData("10/4=", "2.5")]
    [InlineData("5+=", "10")]
    [InlineData("200+10%=", "220")]
    [InlineData("50%", "0.5")]
    [InlineData("1.5+1.5=", "3")]
    public void Evaluates(string keys, string display) => Assert.Equal(display, Type(keys).Display);

    [Fact]
    public void DivideByZero_ShowsMessage_AndRecoversOnNextDigit()
    {
        var e = Type("5/0=");
        Assert.True(e.IsError);
        Assert.Equal("Cannot divide by 0", e.Display);
        e.InputDigit(7);
        Assert.Equal("7", e.Display);
        Assert.False(e.IsError);
    }

    [Fact]
    public void Backspace_SignToggle_ClearEntry()
    {
        var e = Type("123");
        e.Backspace();
        Assert.Equal("12", e.Display);
        e.ToggleSign();
        Assert.Equal("-12", e.Display);
        e.ClearEntry();
        Assert.Equal("0", e.Display);
    }

    [Fact]
    public void RepeatedOperator_ReplacesPending() => Assert.Equal("1", Type("4+-3=").Display);
}

public class CalculatorViewModelTests
{
    [Fact]
    public void GstTab_RecomputesLive()
    {
        var vm = new CalculatorViewModel { GstAmountText = "1180", IsGstInclusive = true };
        Assert.Equal("1,000.00", vm.TaxableText);
        Assert.Equal("1,180.00", vm.GstTotalText);
    }

    [Fact]
    public void MarginTab_DrivenByMarginPercent()
    {
        var vm = new CalculatorViewModel { CostText = "80", IsDriveByMargin = true, MarginPercentText = "20" };
        Assert.Equal("100.00", vm.ComputedSellingText);
        Assert.Equal("20.00", vm.ProfitText);
    }
}
