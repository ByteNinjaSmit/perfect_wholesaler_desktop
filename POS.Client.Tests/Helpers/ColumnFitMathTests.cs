using System.Linq;
using POS.Client.Helpers;
using Xunit;

namespace POS.Client.Tests.Helpers;

public class ColumnFitMathTests
{
    // A wrapping text column: one line, header wrapped, broken at words, broken anywhere.
    private static ColumnRoom Text(double preferred, double word = 80, double floor = 64) =>
        new(preferred, preferred, word, floor, preferred);

    private static ColumnRoom Solid(double width) => new(width, width, width, width, 0);

    [Fact]
    public void SpareSpace_IsSharedByWeight_AndSolidColumnsStayAsTheyAre()
    {
        var widths = ColumnFitMath.Fit(new[] { Text(100), Text(300), Solid(200) }, 1000);

        Assert.Equal(new double[] { 200, 600, 200 }, widths);
    }

    [Fact]
    public void WhenShort_HeadersWrapBeforeAnyCellDoes()
    {
        var money = new ColumnRoom(140, 90, 90, 90, 140);

        var widths = ColumnFitMath.Fit(new[] { money, Text(300) }, 400);

        Assert.Equal(new double[] { 100, 300 }, widths);
    }

    [Fact]
    public void WhenShorter_OnlyTheWidestTextColumnsWrap()
    {
        var widths = ColumnFitMath.Fit(new[] { Text(90), Text(500), Text(300), Solid(100) }, 690);

        Assert.Equal(new double[] { 90, 250, 250, 100 }, widths);
    }

    [Fact]
    public void Words_AreBrokenOnlyWhenWrappingBetweenThemIsNotEnough()
    {
        var columns = new[] { Text(300, word: 150), Text(300, word: 70) };

        Assert.Equal(new double[] { 150, 70 }, ColumnFitMath.Fit(columns, 220));
        Assert.Equal(new double[] { 90, 90 }, ColumnFitMath.Fit(columns, 180));
    }

    [Fact]
    public void WhenEvenTheFloorsDoNotFit_TheyAreKept_SoTheGridScrolls()
    {
        var widths = ColumnFitMath.Fit(new[] { Text(300), Solid(200) }, 100);

        Assert.Equal(new double[] { 64, 200 }, widths);
    }

    [Fact]
    public void Widths_AreWholePixels_ThatFillTheRoom()
    {
        var widths = ColumnFitMath.Fit(new[] { Text(100.4), Text(100.4), Text(100.4) }, 1000.7);

        Assert.All(widths, w => Assert.Equal(System.Math.Floor(w), w));
        Assert.Equal(1000, widths.Sum());
    }

    [Theory]
    [InlineData("₹ 88,61,375.00", true)]
    [InlineData("-1,200.00", true)]
    [InlineData("30/12/2026 05:45 PM", true)]
    [InlineData("+91 98765 43210", true)]
    [InlineData("12 days", true)]
    [InlineData("12.5 kg", true)]
    [InlineData("SR-2026-000120", false)]
    [InlineData("PERFECT WHOLESALER 2", false)]
    [InlineData("-", false)]
    [InlineData("", false)]
    public void Figures_AreTellableFromText(string value, bool figure) =>
        Assert.Equal(figure, DataGridColumnMeasurer.IsFigure(value));
}
